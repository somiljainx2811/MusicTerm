using System;
using MusicTerm.Platform;

namespace MusicTerm.Platform
{
    /// <summary>Reads tags and embedded lyrics with TagLibSharp (works for mp3, m4a, flac, ogg, opus, wma, wav...).</summary>
    public sealed class TagLibReader : ITagReader
    {
        public TrackInfo? Read(string path)
        {
            try
            {
                using var f = TagLib.File.Create(path);
                var t = f.Tag;
                return new TrackInfo
                {
                    Title = t.Title,
                    Artist = !string.IsNullOrWhiteSpace(t.FirstPerformer) ? t.FirstPerformer : t.FirstAlbumArtist,
                    Album = t.Album,
                    Genre = t.FirstGenre,
                    Year = t.Year,
                    TrackNumber = t.Track,
                    Duration = f.Properties.Duration,
                };
            }
            catch { return null; }
        }

        public string? ReadLyrics(string path)
        {
            try
            {
                using var f = TagLib.File.Create(path);
                var l = f.Tag.Lyrics;
                return string.IsNullOrWhiteSpace(l) ? null : l;
            }
            catch { return null; }
        }
    }
}
