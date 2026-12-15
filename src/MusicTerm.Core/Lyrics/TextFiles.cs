using System;
using System.IO;
using System.Text;

namespace MusicTerm.Lyrics
{
    internal static class TextFiles
    {
        /// <summary>UTF-8 (with or without BOM); if the bytes are not valid UTF-8, assume a legacy Western encoding.</summary>
        public static string ReadAllTextSmart(string path)
        {
            var bytes = File.ReadAllBytes(path);
            try { return new UTF8Encoding(false, true).GetString(bytes).TrimStart('\uFEFF'); }
            catch (DecoderFallbackException) { return Encoding.Latin1.GetString(bytes); }
        }
    }
}
