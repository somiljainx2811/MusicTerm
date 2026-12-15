using System;
using System.IO;
using System.Text;

namespace MusicTerm.Platform
{
    /// <summary>
    /// Crash-safe file writes (ported from Loopback's <c>util/atomic_file</c>).
    /// A write goes to "<c>path.tmp</c>" first, is flushed to disk, and is then swapped into place,
    /// keeping the previous version as "<c>path.bak</c>". A crash or power loss mid-write can
    /// therefore never leave <c>path</c> half-written, and a corrupt file can be recovered from the backup.
    /// </summary>
    public static class AtomicFile
    {
        private static readonly UTF8Encoding Utf8NoBom = new(false);

        public static void WriteAllText(string path, string content)
        {
            if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("Path is empty.", nameof(path));

            var full = Path.GetFullPath(path);
            var dir = Path.GetDirectoryName(full);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

            var tmp = full + ".tmp";
            var bak = full + ".bak";

            using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
            using (var sw = new StreamWriter(fs, Utf8NoBom))
            {
                sw.Write(content);
                sw.Flush();
                fs.Flush(true); // fsync
            }

            try
            {
                if (File.Exists(full))
                    File.Replace(tmp, full, bak, ignoreMetadataErrors: true);
                else
                    File.Move(tmp, full);
            }
            catch
            {
                try { if (File.Exists(tmp)) File.Delete(tmp); } catch { /* best effort */ }
                throw;
            }
        }

        /// <summary>Reads the file; returns false if it does not exist or cannot be read.</summary>
        public static bool TryReadAllText(string path, out string text)
        {
            text = string.Empty;
            try
            {
                if (!File.Exists(path)) return false;
                text = File.ReadAllText(path, Encoding.UTF8);
                return true;
            }
            catch { return false; }
        }

        /// <summary>
        /// Reads <paramref name="path"/>; if it is missing or <paramref name="isValid"/> rejects it,
        /// falls back to "<c>path.bak</c>".
        /// </summary>
        public static bool TryReadWithBackup(string path, Func<string, bool> isValid, out string text)
        {
            if (TryReadAllText(path, out text) && isValid(text)) return true;
            if (TryReadAllText(path + ".bak", out text) && isValid(text)) return true;
            text = string.Empty;
            return false;
        }
    }
}
