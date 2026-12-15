namespace MusicTerm.Lyrics
{
    public sealed class LyricLine
    {
        public double Time { get; }
        public string Text { get; }

        public LyricLine(double time, string text)
        {
            Time = time;
            Text = text;
        }
    }
}
