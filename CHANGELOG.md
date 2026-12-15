# Changelog

All notable changes are listed here, newest first. Versions follow [Semantic Versioning](https://semver.org).

## Unreleased

_Nothing yet._

## 2.0.0 - Fedora + Windows

### Why a major version
MusicTerm 1.x was Windows-only by construction: the window read a hidden Win32 console back with
`ReadConsoleOutputCharacterW`, audio used `WaveOutEvent` / Media Foundation, and prompts used `Console.ReadLine`.
2.0 replaces all three with portable pieces, so one codebase runs on Fedora and Windows.

### Architecture
- **Virtual screen.** Every screen draws into a `ScreenBuffer` (cells with a character and a tone). An Avalonia
  `TerminalView` paints it in theme colours, each run pinned to its exact cell. The same buffer renders to text
  (tests) and SVG (screenshots).
- **`MusicTerm.Core`** holds all logic with no UI, NAudio, TagLib or Avalonia dependency; `MusicTerm` is a thin shell.
- **Pluggable audio backends** behind `IPlaybackBackend`: NAudio on Windows, ffmpeg + PulseAudio/PipeWire on Linux.
  Equalizer, analysis, volume and fades are one shared `AudioChain`.
- **Single UI thread.** Background work reports through `Post`; the audio thread only sets flags. The old code mutated
  state from several threads without locks.
- Per-OS data folders (XDG on Linux, `%APPDATA%` on Windows), `MUSICTERM_HOME` / `--data-dir` for portable use.
- Crash-safe, atomic writes with `.bak` recovery. The old `state.json` is imported on first run.

### Added
- Spectrum visualizer (Now Playing and `F8`) with RMS / peak meters; 10-band equalizer with 9 presets
- Sleep timer with fade-out; previous-track history; shuffle that does not scramble the queue
- Command palette (`Ctrl+P`, 58 commands); five themes; three window sizes; opacity; remembered window position; reactive accent
- Lyric search across the library (BM25) that plays from the matching line (`Ctrl+F`)
- Library cache with incremental background rescans; filters (All, Favorites, Recent, Top); five sort orders; play-all
- Favorites; listening stats (`F9`); persistent playlists with M3U8 import / export
- Resource Guardian (CPU / RAM / battery) and battery-saver mode
- Command-line control and single-instance behaviour (`musicterm --next`, ...)
- Optional local AI mix through Ollama (schema-constrained JSON)
- Native file / folder pickers, clipboard, paste into text boxes; click the progress bar to seek; mouse-wheel volume
- Lyrics: embedded tags, plain-text lyrics, `[offset:]`, YouTube auto-caption de-duplication, Latin-1 files, CJK-correct layout, wrapped lines

### Changed
- `Esc` steps back to Now Playing; from Now Playing it quits (it used to quit from every screen). `Q` and `Ctrl+Q` quit anywhere.
- The default library sort is by title; the music folder defaults to your `Music` folder instead of `./music`.
- Settings is a navigable list; the original `M`, `L`, `U`, `,` `.` hotkeys still work.
- Seeking while paused is lazy on Linux (nothing is decoded until you press play).
- Playback speed preserves pitch on Linux; Windows keeps the resampler.

### Fixed
- Playlists were never saved; they are now.
- The library was re-scanned synchronously with TagLib on every launch.
- SRT parsing rejected `.` milliseconds and repeated YouTube caption lines; LRC ignored `[offset:]`.
- The FFT result was computed but never shown.
- Lyric time-travel always resumed playback even if you started paused.

### Removed
- The Win32 console bridge, `LegacyAppContext` and the unused `PlaybackEvents` (which referenced NAudio's `Complex`).

## 1.0.0
Windows-only Avalonia wrapper around a console music player.
