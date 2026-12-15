using System.Collections.Generic;
using MusicTerm.Core;

namespace MusicTerm.UI
{
    public sealed class ModeManager
    {
        private readonly MusicTermContext _context;
        private readonly Dictionary<ModeType, IMode> _modes = new();

        public IMode Active { get; private set; }

        public ModeManager(MusicTermContext context)
        {
            _context = context;

            Register(new NowPlayingMode());
            Register(new LibraryMode());
            Register(new LyricsMode());
            Register(new SettingsMode());
            Register(new InstructionMode());
            Register(new AuthorMode());
            Register(new PlaylistMode());
            Register(new VisualizerMode());
            Register(new StatsMode());
            Register(new LyricSearchMode());
            Register(new AiMixMode());

            Active = _modes[ModeType.NowPlaying];
            Active.OnEnter(_context);
        }

        private void Register(IMode mode) => _modes[mode.Type] = mode;

        public void Switch(ModeType type)
        {
            if (!_modes.TryGetValue(type, out var next) || ReferenceEquals(next, Active)) return;
            Active?.OnExit(_context);
            Active = next;
            Active.OnEnter(_context);
            _context.Palette.Close();
        }
    }
}
