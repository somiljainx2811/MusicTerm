using System;

namespace MusicTerm.UI.Context
{
    /// <summary>Tracks when the user last pressed a key (the UI can dim or slow down when idle).</summary>
    public sealed class UiContextAnalyzer
    {
        private DateTime _lastInput = DateTime.UtcNow;
        public void NotifyInput() => _lastInput = DateTime.UtcNow;
        public double IdleSeconds => (DateTime.UtcNow - _lastInput).TotalSeconds;
        public bool IsIdle => IdleSeconds > 10;
    }
}
