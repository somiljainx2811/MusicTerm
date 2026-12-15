<div align="center">

<img src="assets/banner.svg" alt="MusicTerm: a tiny, themeable, terminal-style music player for Fedora and Windows" width="100%">

<br>

<img src="https://img.shields.io/badge/.NET-9-5468F0?style=for-the-badge&logo=dotnet&logoColor=white&labelColor=1A1C23" alt=".NET 9">
<img src="https://img.shields.io/badge/UI-Avalonia_11-9B6BFF?style=for-the-badge&logo=avaloniaui&logoColor=white&labelColor=1A1C23" alt="Avalonia 11">
<img src="https://img.shields.io/badge/Platform-Fedora_Linux-F5A525?style=for-the-badge&logo=fedora&logoColor=white&labelColor=1A1C23" alt="Fedora Linux">
<img src="https://img.shields.io/badge/Platform-Windows_10%2F11-51A2DA?style=for-the-badge&logo=windows&logoColor=white&labelColor=1A1C23" alt="Windows 10 and 11">
<img src="https://img.shields.io/badge/Audio-ffmpeg_%2B_PipeWire_%7C_NAudio-3ED68C?style=for-the-badge&labelColor=1A1C23" alt="ffmpeg and PipeWire on Linux, NAudio on Windows">
<img src="https://img.shields.io/badge/Automated_tests-139-3ED68C?style=for-the-badge&labelColor=1A1C23" alt="139 automated tests">
<img src="https://img.shields.io/badge/Privacy-100%25_offline-3ED68C?style=for-the-badge&labelColor=1A1C23" alt="100% offline">
<img src="https://img.shields.io/badge/%C2%A9-All_rights_reserved-F5606B?style=for-the-badge&labelColor=1A1C23" alt="All rights reserved">

<br><br>

<img src="assets/typing.svg" alt="A tiny always-on-top player. Lyrics follow along. Search every song by a line you remember. Ctrl+P for every action. Fedora and Windows." width="900">

<br>

<b>
<a href="#why">Why</a> &nbsp;·&nbsp;
<a href="#features">Features</a> &nbsp;·&nbsp;
<a href="#how-it-works">How it works</a> &nbsp;·&nbsp;
<a href="#screenshots">Screenshots</a> &nbsp;·&nbsp;
<a href="#quick-start">Quick start</a> &nbsp;·&nbsp;
<a href="#configuration">Configuration</a> &nbsp;·&nbsp;
<a href="#privacy">Privacy</a> &nbsp;·&nbsp;
<a href="#testing">Testing</a> &nbsp;·&nbsp;
<a href="#faq">FAQ</a>
</b>

<br><br>

<img src="assets/divider.svg" alt="" width="80%">

<br>

<img src="assets/stats.svg" alt="2 platforms, 11 screens, 58 palette commands, 5 themes, 9 EQ presets, 139 automated tests, 0 telemetry" width="900">

</div>

<br>

**MusicTerm** is a small music player with the look and feel of a terminal. It lives in a compact,
borderless, always-on-top window, shows **synced lyrics** that follow the song, plays your own files on
**Fedora Linux** and **Windows**, and is driven entirely from the keyboard (with a mouse wheel and
click-to-seek if you want them).

> **Your music and your listening habits stay on your machine.** There is no account, no cloud and no
> telemetry. The only network traffic that can ever happen is the optional AI mix talking to an
> [Ollama](https://ollama.com) server you run yourself.

It is a C# / .NET 9 application with an [Avalonia](https://avaloniaui.net) window. All of the logic (every
screen, the audio engine, the library, lyrics, search) lives in a library, `MusicTerm.Core`, that has **no UI
and no audio dependencies**, so it is unit-tested on any operating system.

<a id="why"></a>

## Why MusicTerm?

Most players are big, heavy windows you have to look at. MusicTerm is the opposite: a tiny strip you keep in a
corner of the screen, that you control without taking your hands off the keyboard, and that knows the words.

<table>
<tr>
<td width="25%" valign="top">

### Tiny
A 44 × 13 character widget by default (60 × 18 and 80 × 24 are one key away). Always on top, borderless,
remembers where you put it.

</td>
<td width="25%" valign="top">

### Keyboard-first
Every screen is an <kbd>F</kbd>-key. <kbd>Ctrl</kbd>+<kbd>P</kbd> opens a fuzzy palette of all 58 actions, so
nothing needs to be memorised.

</td>
<td width="25%" valign="top">

### Lyrics-aware
Synced `.lrc` and `.srt`, plain text, lyrics inside tags, per-song timing offsets, and CJK text laid out
correctly.

</td>
<td width="25%" valign="top">

### Cross-platform
One codebase for Fedora and Windows, with a native audio path on each, and the same equalizer, visualizer and
behaviour on both.

</td>
</tr>
</table>

<a id="features"></a>

## Features

### Eleven screens, one key each

<div align="center">
<img src="assets/screens.svg" alt="The eleven screens of MusicTerm and their keys" width="900">
</div>

Press <kbd>Esc</kbd> in any screen to step back to **Now Playing**; <kbd>Esc</kbd> there quits.

### Playback

| | |
| --- | --- |
| **Transport** | Play / pause, next / previous (a long way into a track, *previous* restarts it; otherwise it walks back through your history), seek ±5 s (±30 s with <kbd>Shift</kbd> or <kbd>Ctrl</kbd>), click the progress bar to seek |
| **Queue** | Queue, play next, reorder with <kbd>Shift</kbd>+<kbd>↑↓</kbd>, remove, clear; the queue is restored on the next launch |
| **Repeat / shuffle** | Repeat off / track / all. Shuffle draws randomly from the queue **without scrambling the list you see** |
| **Speed** | 0.5× to 4×. On Linux the pitch is preserved (ffmpeg `atempo`); on Windows it uses the resampler as before, so pitch follows speed |
| **Equalizer** | 10-band graphic EQ with nine presets, the same filter code on both platforms |
| **Sleep timer** | 15 / 30 / 45 / 60 minutes or *after this track*; the music **fades out** over the last seconds, then pauses |
| **Resume** | Reopens on the last track, at the same position, paused |
| **Time travel** | <kbd>A</kbd> / <kbd>D</kbd> pauses and scrubs one second at a time while the lyric for that moment is shown; <kbd>Enter</kbd> jumps there, <kbd>Esc</kbd> returns to where you were |

<details>
<summary><b>Equalizer presets (chart)</b></summary>
<br>

<div align="center">
<img src="assets/eq.svg" alt="Nine equalizer presets: gain in dB across ten bands from 31 Hz to 16 kHz" width="900">
</div>

A preamp lowers the whole curve by the largest boost so the equalizer itself never clips. The filters are
RBJ-cookbook peaking biquads and are covered by tests that measure their gain on real sine waves.

</details>

### Lyrics

- **Where it looks**, in order: a file you bound by hand (<kbd>L</kbd> in the Library), `song.lrc` / `song.srt` next to the audio, your lyrics folder (mirroring the music folder, or by file name), then lyrics **embedded in the file's tags**.
- **Formats:** `.lrc` with several timestamps per line, `[offset:]` headers, `[mm:ss:xx]` variants and enhanced word tags; `.srt` with `.` or `,` milliseconds, tags stripped, and the **repeated lines of YouTube auto-captions removed**.
- **Plain-text lyrics** (no timestamps) are shown and scroll with <kbd>↑</kbd> <kbd>↓</kbd>.
- **Per-song timing:** <kbd>,</kbd> and <kbd>.</kbd> shift the lyrics by 100 ms for the current song; there is also a global offset.
- **Any script.** Japanese, Chinese and Korean are double-width; the screen buffer lays them out on a real cell grid and never splits a character. Old Latin-1 `.lrc` files are read correctly too.
- **Lyric search** (<kbd>Ctrl</kbd>+<kbd>F</kbd>): type a line you remember and every song in your library is searched with **BM25 ranking** (the same retrieval model [Loopback](#built-with) uses for code search). Each hit carries its timestamp, so <kbd>Enter</kbd> plays that song **from that line**.

### Library, playlists and favorites

- **Fast start-up.** Tags are cached; launching shows your library immediately and a background rescan re-reads only files that changed.
- **Filters:** All · ♥ Favorites · Recent · Top (most played), plus incremental search and five sort orders.
- **Playlists are saved** and can be **exported and imported as `.m3u8`**. Exports use relative paths, and imports resolve entries by path *or* by file name, so a playlist made on Windows works on Fedora.
- **Listening stats:** a play counts after 30 seconds (or half of a short track), like scrobbling services; the Stats screen shows total time, the last seven days and your top tracks.

### Visualizer and Resource Guardian

- A real **spectrum analyzer**: 1024-point FFT, log-spaced bands, smoothing and peak-hold, drawn with Unicode block characters in the Now Playing screen and full-window on <kbd>F8</kbd>, with RMS and peak meters.
- The **Resource Guardian** (an idea from Loopback's resource monitor) samples CPU, RAM and battery. When a laptop is **unplugged below 20 %** it switches to *battery saver*: the frame rate drops and the visualizer pauses, until the battery recovers to 25 % or you plug in. It has hysteresis, so it never flaps. Force it on or off in Settings.

### Themes, size and window

Five themes with real colour (Classic Dark, Fedora Blue, Solarized Dark, Paper Light, Amber Terminal), an optional **reactive accent** that warms up with loudness, three window sizes, adjustable opacity, always-on-top, and a remembered position. Drag the title box to move the window.

<div align="center">
<img src="docs/screenshots/theme-fedora-blue.svg" alt="Now Playing in the Fedora Blue theme" width="32%">
<img src="docs/screenshots/theme-paper-light.svg" alt="Now Playing in the Paper Light theme" width="32%">
<img src="docs/screenshots/theme-amber-terminal.svg" alt="Now Playing in the Amber Terminal theme" width="32%">
</div>

### Control it from outside

A tiny named-pipe channel (a Unix socket on Linux) makes MusicTerm single-instance and lets you drive a running player from the command line, which is all you need for **media keys**:

```bash
musicterm --play-pause      musicterm --next        musicterm --prev
musicterm --volume-up       musicterm --volume-down musicterm --status
musicterm --sleep 30        musicterm --toggle-top  musicterm --quit
```

On Fedora, bind them in **Settings → Keyboard → Custom Shortcuts** (for example, <kbd>Play</kbd> → `musicterm --play-pause`). On Windows, use PowerToys Keyboard Manager or an AutoHotkey script.

### AI mix *(optional, off by default)*

Describe a mood (*"calm focus music for studying"*, *"upbeat songs for a run"*) and a **local** model running in Ollama picks songs from **your** library. Only tag text (title, artist, album, genre, year) is sent, only to your own Ollama, and the answer is validated against your library, so the model cannot invent tracks. The reply is constrained with a **JSON Schema**, the same technique Communication Coach uses to make small models dependable. Play it, queue it, or save it as a playlist.

### What came from the other projects

MusicTerm stayed the main project. These ideas were brought across from your other repositories because they fit a player; the rest (C++, GPU rendering, docking, Markdown vaults, coding agents) did not.

| Idea | Origin | In MusicTerm |
| --- | --- | --- |
| Crash-safe writes (temp file, fsync, swap, `.bak`) | Loopback `atomic_file` | `state.json`, stats and the library cache cannot be left half-written; a corrupt file falls back to its backup |
| CPU / RAM / battery monitor with a deterministic policy | Loopback resource monitor | Resource Guardian and battery saver |
| BM25 retrieval | Loopback `repo_index` | Lyric search across the whole library |
| Local Ollama client with schema-constrained JSON | Loopback, Communication Coach | AI mix |
| Native file / folder picker | Loopback | Setting the music folder, binding lyrics, importing playlists |
| Command palette | AppShell, Notes | <kbd>Ctrl</kbd>+<kbd>P</kbd>, 58 commands with fuzzy search |
| Feature toggles page | AppShell | Settings: every optional feature can be switched off |
| Audio level / spectrum idea | AppShell signal-level compute | Spectrum analyzer, RMS and peak meters |
| Fedora setup script | Notes-fedora | `scripts/fedora-setup.sh` |
| Pure-logic tests with mocks | Communication Coach | A 139-test suite and a fake Ollama |

<a id="how-it-works"></a>

## How it works

<div align="center">
<img src="assets/flow.svg" alt="Animated architecture: the window feeds keys into the core, which drives the audio engine and one of two playback backends" width="100%">
</div>

### The idea: draw to a grid, not to a console

The original MusicTerm wrote text to a hidden **Windows console** and the window copied that console back
with `ReadConsoleOutputCharacterW`. It was clever, but it could only ever run on Windows, it threw away every
colour, and it made things like pickers impossible (`Console.ReadLine` in a GUI).

Now every screen draws into a **`ScreenBuffer`**: a grid of cells, each with a character and a semantic
*tone* (normal, dim, accent, selected, spectrum...). A theme turns tones into colours, and a small Avalonia
control paints the grid with each run pinned to its exact cell. That one change is what makes the app
cross-platform, themeable, testable (a test can read the screen as text) and able to take real colour.

```mermaid
flowchart LR
  K([Keys and mouse]) --> W
  subgraph W["Window - Avalonia"]
    TV["TerminalView<br/>paints cells"]
    H["Host services<br/>pickers, clipboard"]
  end
  W -->|key events| CTX
  subgraph CORE["MusicTerm.Core - no UI, no audio libraries"]
    CTX["MusicTermContext<br/>one Tick per frame"]
    MODES["11 screens, palette, prompt"]
    SB["ScreenBuffer<br/>cells + tones"]
    ENG["AudioEngine<br/>queue, repeat, sleep"]
    CHAIN["AudioChain<br/>EQ, FFT, volume"]
    CTX --> MODES --> SB
    CTX --> ENG --> CHAIN
  end
  SB -->|snapshot| TV
  CHAIN --> BE{"Playback backend"}
  BE -->|Windows| NA["NAudio<br/>WaveOut"]
  BE -->|Fedora| FF["ffmpeg decode<br/>PipeWire / PulseAudio"]
  CTX <-->|optional| OL[("Ollama<br/>127.0.0.1")]
```

<details>
<summary><b>One frame, step by step (sequence diagram)</b></summary>
<br>

```mermaid
sequenceDiagram
  autonumber
  participant T as UI timer
  participant C as MusicTermContext
  participant I as InputManager
  participant M as Active screen
  participant A as AudioEngine
  participant B as Backend thread
  participant V as TerminalView
  B-->>A: sets "ended" flag, publishes FFT frame
  T->>C: Tick
  C->>C: run work posted by background tasks
  C->>I: Poll
  I->>M: HandleInput (prompt, palette, Ctrl keys, screen, global keys)
  C->>A: Tick (end of track, sleep timer, energy)
  C->>C: stats, Guardian sample, autosave
  C->>M: Render into ScreenBuffer
  C-->>T: changed? (compared with the last frame)
  T->>V: Present when changed
```

Everything the UI touches runs on one thread. Background work (library scan, lyric index, Ollama) reports back
through `Post`, and the audio thread only sets flags, so there are no locks in the screens.

</details>

<details>
<summary><b>The audio pipeline on each platform</b></summary>
<br>

```mermaid
flowchart LR
  subgraph WIN["Windows"]
    direction LR
    R1["AudioFileReader<br/>or Media Foundation"] --> S1["speed: resampler"] --> C1
  end
  subgraph LIN["Fedora / Linux"]
    direction LR
    R2["ffmpeg process<br/>-ss seek, atempo speed<br/>float32 PCM"] --> C2
  end
  C1["AudioChain"] --> O1["WaveOutEvent"]
  C2["AudioChain"] --> O2["PulseAudio simple API<br/>(PipeWire serves it)"]
  C1 -.->|same code| C2
```

`AudioChain` applies the equalizer, then takes a 1024-sample window for the visualizer (RMS, peak, FFT), then
volume and fade, with a per-buffer ramp so volume changes never click. Backends only decode and output.

On Linux, seeking and changing speed restart ffmpeg at the new position (fast with `-ss`); pausing simply
stops feeding the sound server, so it is instant. If ffmpeg is missing the app still starts and tells you
exactly what to install when you press play.

</details>

<details>
<summary><b>Battery saver policy (state diagram)</b></summary>
<br>

```mermaid
stateDiagram-v2
  [*] --> Normal
  Normal --> Saver: on battery and below 20 percent
  Saver --> Normal: plugged in, or back to 25 percent
  Normal --> Saver: setting forced On
  Saver --> Normal: setting forced Off
```

In *Saver* the UI renders at 4 frames per second instead of up to 25 and the visualizer is paused. Between 20 %
and 25 % the state is kept, so it does not flap.

</details>

<details>
<summary><b>The screen buffer and themes</b></summary>
<br>

| Concept | Detail |
| --- | --- |
| Cell | a Unicode code point and a **tone**; wide characters take two cells (the second is a continuation marker) |
| Tones | `Normal, Dim, Bright, Accent, Good, Warn, Error, Selected, Title, Progress, ProgressDim, Heart, Spec1-3` |
| Theme | maps each tone to a colour, plus background, selection and border; `WithReactiveAccent` pushes the accent toward a hot colour with loudness |
| Sizes | Compact 44 × 13 (the original), Comfortable 60 × 18, Large 80 × 24; the window is sized from the measured font cell |
| Fonts | JetBrains Mono, Cascadia Mono, Consolas, DejaVu Sans Mono, Liberation Mono, then the system monospace |

The same buffer renders to plain text (tests), to SVG (the screenshots below) and to the Avalonia control.

</details>

<a id="screenshots"></a>

## Screenshots

> These are **rendered from the real UI code** by [`tools/ScreenshotGen`](tools/ScreenshotGen/) with a made-up
> demo library (the lyrics are invented), so the grid content is exactly what the app draws; only the window
> frame is approximated. Regenerate them with `scripts/make-screenshots.sh`, or replace any file with a real
> screenshot of the same name.

<table>
<tr>
<td width="50%"><img src="docs/screenshots/now-playing.svg" alt="Now Playing with progress, spectrum and a lyric preview"><br><sub><b>Now Playing.</b> Progress (click to seek), spectrum, sleep timer, EQ and a lyric preview.</sub></td>
<td width="50%"><img src="docs/screenshots/lyrics.svg" alt="The Lyrics screen following the current line"><br><sub><b>Lyrics.</b> The current line is centred and highlighted; long lines wrap.</sub></td>
</tr>
<tr>
<td width="50%"><img src="docs/screenshots/library.svg" alt="The Library with filters and favorites"><br><sub><b>Library.</b> Filters, ♥ favorites, the playing track marked ♪.</sub></td>
<td width="50%"><img src="docs/screenshots/lyric-search.svg" alt="Lyric search results with timestamps"><br><sub><b>Lyric search.</b> Find a song by a line; <kbd>Enter</kbd> plays from there.</sub></td>
</tr>
<tr>
<td width="50%"><img src="docs/screenshots/visualizer.svg" alt="The spectrum analyzer with RMS and peak meters"><br><sub><b>Visualizer.</b> Spectrum with peak-hold, and RMS / peak meters.</sub></td>
<td width="50%"><img src="docs/screenshots/palette.svg" alt="The command palette filtered by 'eq'"><br><sub><b>Command palette.</b> Fuzzy search across every action.</sub></td>
</tr>
<tr>
<td width="50%"><img src="docs/screenshots/stats.svg" alt="Listening statistics"><br><sub><b>Stats.</b> Time listened, the last seven days and your top tracks.</sub></td>
<td width="50%"><img src="docs/screenshots/stats-system.svg" alt="CPU, RAM, battery and saver mode"><br><sub><b>System.</b> The Resource Guardian's view of the machine.</sub></td>
</tr>
<tr>
<td width="50%"><img src="docs/screenshots/playlists.svg" alt="Playlists"><br><sub><b>Playlists.</b> Saved automatically; <kbd>E</kbd> exports, <kbd>I</kbd> imports.</sub></td>
<td width="50%"><img src="docs/screenshots/settings.svg" alt="Settings"><br><sub><b>Settings.</b> A navigable list with the original hotkeys kept.</sub></td>
</tr>
</table>

<div align="center">
<img src="docs/screenshots/now-playing-large.svg" alt="Now Playing in the Large 80 by 24 window" width="80%">
<br><sub><b>Large window</b> (80 × 24): more spectrum, more lyric lines.</sub>
</div>

<a id="quick-start"></a>

## Quick start

| | Fedora Linux | Windows |
| --- | --- | --- |
| **OS** | Fedora Workstation 41 or newer (X11 or Wayland session) | Windows 10 / 11, 64-bit |
| **Build tools** | .NET 9 SDK (`dotnet-sdk-9.0`) | .NET 9 SDK |
| **Audio** | `ffmpeg-free` + PipeWire (`pipewire-pulseaudio`, installed by default) | built in (NAudio) |
| **Disk** | roughly 100 MB, plus your music | roughly 100 MB, plus your music |
| **Network** | only for the one-time package downloads | same |

### Fedora

```bash
scripts/fedora-setup.sh            # installs packages, builds, runs the tests
scripts/fedora-setup.sh --install  # ...and adds a launcher and a menu entry under ~/.local
```

Or by hand:

```bash
sudo dnf install dotnet-sdk-9.0 ffmpeg-free pipewire-pulseaudio
dotnet run --project src/MusicTerm -c Release
```

`ffmpeg-free` (or RPM Fusion's `ffmpeg`, either works) decodes MP3, AAC / M4A, FLAC, Ogg and Opus. If a file will not play, install Fedora's full
build from RPM Fusion: `scripts/fedora-setup.sh --full-codecs`.

### Windows

```powershell
powershell -ExecutionPolicy Bypass -File scripts\windows-setup.ps1            # build + test
powershell -ExecutionPolicy Bypass -File scripts\windows-setup.ps1 -Install   # ...and add a Start menu shortcut
```

Or `dotnet run --project src\MusicTerm -c Release`.

### First run

1. Press <kbd>F4</kbd>, choose **Music folder**, press <kbd>Enter</kbd> and then <kbd>Tab</kbd> to browse (or type / paste a path with <kbd>Ctrl</kbd>+<kbd>V</kbd>). By default MusicTerm uses your `Music` folder.
2. <kbd>F2</kbd> to open the library, <kbd>Enter</kbd> to play a track.
3. Press <kbd>Ctrl</kbd>+<kbd>P</kbd> any time to see everything you can do.

<a id="configuration"></a>

## Configuration

### Keyboard

| Key | Action |
| --- | --- |
| <kbd>F1</kbd> … <kbd>F9</kbd> | Now Playing · Library · Lyrics · Settings · Help · Playlists · About · Visualizer · Stats |
| <kbd>Ctrl</kbd>+<kbd>P</kbd> / <kbd>Ctrl</kbd>+<kbd>F</kbd> | Command palette / lyric search |
| <kbd>Space</kbd> | Play / pause |
| <kbd>←</kbd> <kbd>→</kbd> (<kbd>Shift</kbd>, <kbd>Ctrl</kbd>) | Seek 5 s (30 s) |
| <kbd>↑</kbd> <kbd>↓</kbd>, <kbd>Ctrl</kbd>+<kbd>↑↓</kbd>, mouse wheel | Volume |
| <kbd>N</kbd> / <kbd>P</kbd> | Next / previous |
| <kbd>R</kbd> / <kbd>S</kbd> | Repeat (off, track, all) / shuffle |
| <kbd>M</kbd> | Mute |
| <kbd>+</kbd> / <kbd>-</kbd> / <kbd>0</kbd> | Faster / slower / reset speed |
| <kbd>F</kbd> | Favorite the current track |
| <kbd>T</kbd> | Sleep timer: 15, 30, 45, 60 minutes, after this track, off |
| <kbd>E</kbd> | Next equalizer preset |
| <kbd>Y</kbd> | Copy "Artist – Title" (in Lyrics: the current line) |
| <kbd>A</kbd> / <kbd>D</kbd> | Time travel (Now Playing) |
| <kbd>Esc</kbd> | Back to Now Playing; quits from Now Playing |
| <kbd>Q</kbd> / <kbd>Ctrl</kbd>+<kbd>Q</kbd> | Quit |

<details>
<summary><b>Library, playlist and settings keys</b></summary>
<br>

| Screen | Keys |
| --- | --- |
| **Library** | <kbd>Enter</kbd> play · <kbd>Q</kbd> queue · <kbd>I</kbd> play next · <kbd>P</kbd> add to playlist · <kbd>L</kbd> bind lyrics file · <kbd>F</kbd> favorite · <kbd>/</kbd> search · <kbd>O</kbd> sort · <kbd>1</kbd>–<kbd>4</kbd> filters · <kbd>A</kbd> play everything listed · <kbd>Tab</kbd> / <kbd>V</kbd> queue view (<kbd>Del</kbd> remove, <kbd>Shift</kbd>+<kbd>↑↓</kbd> reorder, <kbd>C</kbd> clear) |
| **Playlists** | <kbd>C</kbd> create · <kbd>Enter</kbd> open · <kbd>P</kbd> play · <kbd>E</kbd> export · <kbd>I</kbd> import · <kbd>R</kbd> rename · <kbd>D</kbd> delete; inside a playlist <kbd>A</kbd> add songs, <kbd>Del</kbd> remove, <kbd>Shift</kbd>+<kbd>↑↓</kbd> reorder |
| **Settings** | <kbd>↑</kbd> <kbd>↓</kbd> select · <kbd>←</kbd> <kbd>→</kbd> change · <kbd>Enter</kbd> edit · the original <kbd>M</kbd> <kbd>L</kbd> <kbd>U</kbd> <kbd>,</kbd> <kbd>.</kbd> hotkeys still work · <kbd>B</kbd> browse for the music folder |
| **Text boxes** | <kbd>Enter</kbd> accept · <kbd>Tab</kbd> browse · <kbd>Ctrl</kbd>+<kbd>V</kbd> paste · <kbd>Ctrl</kbd>+<kbd>U</kbd> clear · <kbd>Esc</kbd> cancel |

</details>

### Command line and environment

| Option / variable | Effect |
| --- | --- |
| `musicterm --data-dir <folder>` | Portable mode: keep everything in that folder (it also gets its own control pipe) |
| `MUSICTERM_HOME` | Same as `--data-dir`, as an environment variable |
| `MUSICTERM_FFMPEG` | Path of the `ffmpeg` binary to use |
| `MUSICTERM_BACKEND=ffmpeg` | Use the ffmpeg backend on Windows too (for pitch-preserving speed) |
| `OLLAMA_HOST` | Ollama address for the AI mix, e.g. `192.168.1.20:11434` (unless you set one in `state.json`) |
| `musicterm --help` | Lists the remote-control commands |

### Your data

| File | Linux | Windows |
| --- | --- | --- |
| Settings, favorites, playlists, queue, resume point (`state.json`) | `~/.config/musicterm/` | `%APPDATA%\MusicTerm\` |
| Listening stats (`stats.json`), exported playlists | `~/.local/share/musicterm/` | `%APPDATA%\MusicTerm\` |
| Library cache (`library.cache.json`) | `~/.cache/musicterm/` | `%LOCALAPPDATA%\MusicTerm\cache\` |

Every write is atomic and leaves a `.bak` beside it. **Copying the settings folder is a complete backup.**
Delete the cache folder at any time; it is rebuilt. Open the settings folder from the palette (*Open settings folder*).

### Fedora notes

- **Wayland.** Avalonia 11's Linux backend is X11, so on a Wayland session MusicTerm runs through **XWayland** (installed by default on Fedora Workstation). Always-on-top is normally honoured for XWayland windows; if your compositor ignores it, use the compositor's own *Always on Top* window action.
- **File pickers** use the desktop portal (`xdg-desktop-portal`). If no dialog appears, type or paste the path instead.
- **Sound** goes through the PulseAudio API that PipeWire provides. If that library is missing, MusicTerm falls back to piping audio to `pw-cat` or `aplay`.
- **Media keys:** bind the `musicterm --…` commands above in GNOME Settings.

<a id="privacy"></a>

## Privacy

- **Local by design.** Playback, lyrics, search, statistics and storage all run on your computer.
- **No account, no telemetry.** Nothing is reported anywhere.
- **The one network feature is opt-in.** The AI mix is **off** until you switch it on in Settings; it talks only to the Ollama address you configure (`127.0.0.1` by default) and sends song *tags*, never audio or file paths.
- **The control pipe is local.** It is a per-user named pipe / Unix socket, not a network port.
- **You own your data.** Plain JSON files you can read, back up and delete.

<a id="testing"></a>

## Testing

[`tests/MusicTerm.Tests`](tests/MusicTerm.Tests/) is a self-contained runner (no test framework to install)
that exits non-zero on any failure, so it works unchanged in CI:

```bash
dotnet run --project tests/MusicTerm.Tests -c Release          # all 139
dotnet run --project tests/MusicTerm.Tests -c Release -- Lyrics # only tests whose name contains "Lyrics"
```

| Area | What is checked |
| --- | --- |
| **Rendering** | Cell clipping, wide (CJK) characters never split, combining marks, themes define every tone, text wrapping, titles that are far too long never overflow a row at any window size |
| **Audio DSP** | FFT peak bin, equalizer gain measured on real sine waves, a flat EQ leaves the samples untouched, volume ramp and clipping, spectrum maps a 1 kHz tone to the right band |
| **Linux backend** | Runs the **real ffmpeg**: decodes a file to the end and reports it, starts at a seek point, 2× speed halves the output, paused seeks are lazy, a corrupt file reports failure instead of "ended", a missing file throws |
| **Engine** | Queue, repeat modes, shuffle without reordering, previous/history, decode failure, sleep timer fade and expiry, clamping |
| **Library and lyrics** | Scan and sort, cache and incremental rescan, M3U8 round trip including Windows paths, LRC / SRT quirks (offset, YouTube duplicates, Latin-1), BM25 ranking including CJK |
| **Persistence** | Atomic write with backup and recovery, full state round trip across a restart, import of the old `state.json` |
| **Screens** | Every screen driven by simulated key presses (library, queue, search, playlists end to end, settings, prompts, palette, time travel, lyric search, stats, visualizer, saver mode), footers never truncated, 15 000 random keystrokes across all screens without a crash or an overflowing row |
| **Integration** | Ollama client against a fake HTTP server (schema sent, answer validated), named-pipe round trip, command-line parsing |

CI ([`.github/workflows/ci.yml`](.github/workflows/ci.yml)) runs the suite and builds the desktop app on Ubuntu and Windows.
The parts that need a real desktop (the Avalonia window, sound output on each OS) are covered by the short
manual checklist in [`docs/VERIFICATION.md`](docs/VERIFICATION.md).

<details>
<summary><b>Code map</b></summary>
<br>

| Path | What |
| --- | --- |
| `src/MusicTerm/` | the desktop shell: `MainWindow`, `TerminalView` (paints the grid), `KeyMap`, `AvaloniaHost` (pickers, clipboard), `NAudioBackend`, `TagLibReader`, `Program` (CLI, single instance) |
| `src/MusicTerm.Core/Core/` | `MusicTermContext`: owns every service and runs one frame |
| `src/MusicTerm.Core/Rendering/` | `ScreenBuffer`, `Canvas` (layout helpers), `Theme`, `TextUtil` (cell widths, wrapping) |
| `src/MusicTerm.Core/UI/` | the eleven screens, the prompt and palette overlays |
| `src/MusicTerm.Core/Audio/` | `AudioEngine`, `PlaybackQueue`, `SleepTimer`, `Dsp/` (FFT, EQ, chain, visualizer), `Linux/` (ffmpeg + PulseAudio) |
| `src/MusicTerm.Core/Library/` | library scan and cache, playlists + M3U8, favorites, listening stats |
| `src/MusicTerm.Core/Lyrics/` | LRC / SRT parsers, lyric resolution, BM25 index |
| `src/MusicTerm.Core/Diagnostics/` | resource monitor and Guardian |
| `src/MusicTerm.Core/Ai/` | Ollama client and the mood DJ |
| `src/MusicTerm.Core/Remote/`, `Input/` | named-pipe control, key routing, command line |
| `src/MusicTerm.Core/Data/`, `Platform/` | saved state, atomic files, per-OS paths, host abstractions |
| `tests/`, `tools/ScreenshotGen/`, `scripts/` | tests, README screenshot renderer, setup scripts |

</details>

<details>
<summary><b>Troubleshooting</b></summary>
<br>

| Symptom | Likely cause | Remedy |
| --- | --- | --- |
| "ffmpeg was not found" when pressing play | ffmpeg is not installed (Linux) | `sudo dnf install ffmpeg-free` |
| A particular file will not play on Fedora | Fedora's free ffmpeg omits some codecs | `scripts/fedora-setup.sh --full-codecs` (RPM Fusion) |
| No sound at all on Linux | No PulseAudio API / sound server | `sudo dnf install pulseaudio-libs pipewire-pulseaudio`; check `pactl info` |
| The library is empty | Wrong music folder, or the files are in an unsupported format | <kbd>F4</kbd> → Music folder; supported: mp3 wav aif aiff wma aac m4a mp4 flac ogg oga opus |
| Lyrics never appear | No `.lrc` / `.srt` found | Put it beside the song, or in the lyrics folder (<kbd>F4</kbd>), or press <kbd>L</kbd> on the song in the Library |
| Lyrics are early or late | The file's timing differs from your encode | <kbd>,</kbd> / <kbd>.</kbd> in the Lyrics screen (per song) |
| Window will not stay on top (Linux) | The compositor ignores the hint | Use the window manager's *Always on Top* action |
| A folder dialog does not appear (Linux) | No desktop portal | Type or paste the path in the text box instead |
| AI mix: "Cannot reach Ollama" | Ollama is not running | `ollama serve`, then `ollama pull llama3.2`; set the model in <kbd>F4</kbd> |
| A second launch does nothing | It is single-instance: it brought the first window forward | Use `--data-dir` for a separate portable instance |
| Something is wrong with settings | A corrupt file | Delete `state.json` (the `.bak` is tried first automatically) |

</details>

## Roadmap

**Done**

- [x] Runs on Fedora and Windows from one codebase (virtual screen instead of a Win32 console)
- [x] Real colour, five themes, three window sizes, remembered position and opacity
- [x] Native audio on each OS with a shared equalizer, analyzer, volume and fade
- [x] Spectrum visualizer, level meters, sleep timer with fade-out, nine EQ presets
- [x] Command palette, favorites, listening stats, persistent playlists with M3U8 import / export
- [x] Library cache with incremental rescans; lyric search with BM25; CJK-correct layout
- [x] Resource Guardian and battery saver; command-line control and single instance
- [x] Optional local AI mix

**Not included yet**

- [ ] Native media-key and "now playing" integration (MPRIS on Linux, SMTC on Windows); the command line covers it for now
- [ ] Gapless playback and crossfade
- [ ] Album art
- [ ] Native Wayland window (waiting on Avalonia)
- [ ] A packaged build (Flatpak / RPM / MSIX)
- [ ] ReplayGain / loudness normalisation
- [ ] A lyric editor that records timestamps as you tap

<a id="faq"></a>

## FAQ

<details>
<summary><b>Does it upload anything?</b></summary>
<br>
No. It makes no network connections unless you switch on the AI mix, and then only to your own Ollama server.
</details>

<details>
<summary><b>Why does it look like a terminal but run in a window?</b></summary>
<br>
It is a deliberate design: a fixed character grid is compact, readable and fully keyboard-driven. The window
paints that grid itself, so it needs no console and works the same on every OS.
</details>

<details>
<summary><b>Which audio formats work?</b></summary>
<br>
MP3, WAV, AIFF, WMA, AAC, M4A, MP4, FLAC, Ogg, Opus. Windows decodes with the operating system; Fedora decodes with
ffmpeg (<code>ffmpeg-free</code> for the common ones, RPM Fusion's <code>ffmpeg</code> for everything).
</details>

<details>
<summary><b>Why is speed change different on Windows and Linux?</b></summary>
<br>
On Linux ffmpeg's time-stretching keeps the pitch. The Windows path keeps the original resampler (as in version 1),
which changes pitch with speed. Set <code>MUSICTERM_BACKEND=ffmpeg</code> on Windows to use the ffmpeg path there too.
</details>

<details>
<summary><b>Can I use my old settings?</b></summary>
<br>
Yes. The first launch imports a <code>state.json</code> from the folder the old version ran in (volume, speed,
shuffle, repeat, lyric offsets and bindings, the queue and the resume point). Paths that do not exist on this
computer (for example <code>C:\Music</code> on Fedora) are ignored and your Music folder is used instead.
</details>

<details>
<summary><b>What changed from version 1?</b></summary>
<br>
See the <a href="CHANGELOG.md">changelog</a>. In short: the Win32-console trick is gone, so it runs on Fedora; the
project is split into <code>MusicTerm.Core</code> and a thin desktop shell; <kbd>Esc</kbd> now steps back to Now
Playing instead of quitting from every screen (<kbd>Q</kbd> and <kbd>Ctrl</kbd>+<kbd>Q</kbd> still quit anywhere);
playlists are finally saved; and many features were added.
</details>

<details>
<summary><b>How do I add a theme or an equalizer preset?</b></summary>
<br>
Themes are in <code>Rendering/Theme.cs</code> and presets in <code>Audio/Dsp/Equalizer.cs</code>. They are plain data:
add an entry, run the tests, and the palette, settings and keys pick it up.
</details>

<details>
<summary><b>How do I add a command to the palette?</b></summary>
<br>
Add a line to <code>Commands/BuiltInCommands.cs</code>. Each command is an id, a label, a hint and an action on the context.
</details>

## Contributing and releases

How the repository is run (branching, Conventional Commits, CI gates, tagged releases, security reporting) is described in
[`docs/GITHUB_WORKFLOW.md`](docs/GITHUB_WORKFLOW.md); see also [`CONTRIBUTING.md`](CONTRIBUTING.md), [`SECURITY.md`](SECURITY.md)
and the [`CHANGELOG`](CHANGELOG.md).

## Built with

MusicTerm stands on excellent open-source work. Each component below is used under **its own license**, which
remains with its authors; nothing in this README relicenses them.

[.NET](https://dotnet.microsoft.com) · [Avalonia](https://avaloniaui.net) · [NAudio](https://github.com/naudio/NAudio) ·
[TagLib#](https://github.com/mono/taglib-sharp) · [FFmpeg](https://ffmpeg.org) · [PipeWire](https://pipewire.org) ·
[PulseAudio](https://www.freedesktop.org/wiki/Software/PulseAudio/) · [Ollama](https://ollama.com) (optional) ·
[JetBrains Mono](https://www.jetbrains.com/lp/mono/) · [DejaVu Sans Mono](https://dejavu-fonts.github.io)

<br>

<div align="center">

<img src="assets/divider.svg" alt="" width="80%">

<br>

## © Copyright

**Copyright © 2026 Somil Jain. All rights reserved.**

This software, its source code, documentation, graphics and all other materials in this repository are the
exclusive property of the copyright holder. **No license is granted.** You may not copy, modify, merge,
publish, distribute, sublicense, sell or create derivative works from any part of it without prior written
permission from the copyright holder.

Third-party components named above remain the property of their respective owners and are used under their
own licenses.

<sub>For permissions and enquiries: jainsomil2006@gmail.com</sub>

<br>

<sub>Made with care, for people who like their music quiet and their keys close.</sub>

</div>
