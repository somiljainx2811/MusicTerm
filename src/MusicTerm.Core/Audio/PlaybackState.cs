using System;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using MusicTerm.Library;

namespace MusicTerm.Audio
{
    public enum RepeatMode
    {
        None,
        Track,
        Playlist
    }

    public sealed class PlaybackState : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler? PropertyChanged;

        private void OnPropertyChanged([CallerMemberName] string? name = null) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

        private bool _isShuffled;
        private double _playbackSpeed = 1.0;
        private float _volume = 1.0f;
        private RepeatMode _repeatMode = RepeatMode.None;
        private DateTime _lastPlayed;
        private bool _isPlaying;

        public Track? CurrentTrack { get; private set; }

        public bool IsPlaying
        {
            get => _isPlaying;
            internal set
            {
                if (_isPlaying != value)
                {
                    _isPlaying = value;
                    OnPropertyChanged();
                    PlayStateChanged?.Invoke(this, value);
                }
            }
        }

        public bool IsShuffled
        {
            get => _isShuffled;
            internal set
            {
                if (_isShuffled != value)
                {
                    _isShuffled = value;
                    OnPropertyChanged();
                    ShuffleStateChanged?.Invoke(this, value);
                }
            }
        }

        public double PlaybackSpeed
        {
            get => _playbackSpeed;
            internal set
            {
                if (value > 0 && value <= AudioEngine.MaxSpeed && Math.Abs(_playbackSpeed - value) > 1e-9)
                {
                    _playbackSpeed = value;
                    OnPropertyChanged();
                    PlaybackSpeedChanged?.Invoke(this, value);
                }
            }
        }

        public float Volume
        {
            get => _volume;
            internal set
            {
                var v = Math.Clamp(value, 0f, 1f);
                if (Math.Abs(_volume - v) > float.Epsilon)
                {
                    _volume = v;
                    OnPropertyChanged();
                    VolumeChanged?.Invoke(this, v);
                }
            }
        }

        public RepeatMode RepeatMode
        {
            get => _repeatMode;
            internal set
            {
                if (_repeatMode != value)
                {
                    _repeatMode = value;
                    OnPropertyChanged();
                    RepeatModeChanged?.Invoke(this, value);
                }
            }
        }

        internal void SetPlaying(bool isPlaying)
        {
            if (_isPlaying != isPlaying)
            {
                _isPlaying = isPlaying;
                OnPropertyChanged(nameof(IsPlaying));
                PlayStateChanged?.Invoke(this, isPlaying);
                if (isPlaying) _lastPlayed = DateTime.UtcNow;
            }
        }

        public bool HasTrack => CurrentTrack != null;
        public DateTime LastPlayed => _lastPlayed;

        public event EventHandler<Track?>? TrackChanged;
        public event EventHandler<bool>? PlayStateChanged;
        public event EventHandler<bool>? ShuffleStateChanged;
        public event EventHandler<double>? PlaybackSpeedChanged;
        public event EventHandler<float>? VolumeChanged;
        public event EventHandler<RepeatMode>? RepeatModeChanged;

        /// <summary>
        /// Update the current track. With <paramref name="force"/> the TrackChanged event fires even when the path
        /// is unchanged (repeat-track), so lyrics and stats always reset.
        /// </summary>
        internal void SetTrack(Track? track, bool autoPlay, bool force = false)
        {
            bool sameTrack = CurrentTrack?.Path == track?.Path;

            if (!sameTrack || force)
            {
                CurrentTrack = track;
                _lastPlayed = DateTime.UtcNow;
                OnPropertyChanged(nameof(CurrentTrack));
                TrackChanged?.Invoke(this, track);
            }

            if (track != null) IsPlaying = autoPlay;
        }

        internal void Clear()
        {
            if (CurrentTrack != null)
            {
                CurrentTrack = null;
                IsPlaying = false;
                OnPropertyChanged(nameof(CurrentTrack));
                TrackChanged?.Invoke(this, null);
            }
        }
    }
}
