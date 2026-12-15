# Manual verification checklist

The automated suite (`dotnet run --project tests/MusicTerm.Tests -c Release`) covers the logic, every screen and the
Linux decode path with a real ffmpeg. These steps cover what needs a real desktop and speakers. Run them once on each
OS before tagging a release (about ten minutes).

## Both platforms
- [ ] `dotnet build MusicTerm.sln -c Release` succeeds with no errors.
- [ ] The window opens borderless and always on top; the title box drags it; right-click shows the menu.
- [ ] Font: box-drawing lines and the spectrum blocks (`▁▂▃▄▅▆▇█`) look right. (Fonts tried in order: JetBrains Mono, Cascadia Mono, Consolas, DejaVu Sans Mono...)
- [ ] `F4` → Music folder → `Enter` → `Tab` opens the native folder dialog **in front of** the player; picking a folder fills the box.
- [ ] `F2` lists tracks; `Enter` plays; sound comes out of the right device.
- [ ] Space pauses instantly; `←` / `→` seek; clicking the progress bar seeks; the wheel changes volume.
- [ ] `+` and `-` change speed (Linux: pitch stays put; Windows: pitch follows speed).
- [ ] `E` cycles equalizer presets and the sound changes; `F8` shows moving bars.
- [ ] Let a track end with a queue: the next track starts; with an empty queue it stops at the start, paused.
- [ ] Put a `.lrc` next to a track: `F3` follows the song; `,` / `.` shift timing; `Ctrl+F` finds a line and jumps to it.
- [ ] A CJK `.lrc` lines up (no half characters, no shifted columns).
- [ ] `T` starts the sleep timer; set 15 min, then `musicterm --sleep 1` and watch it fade and pause.
- [ ] Quit and relaunch: volume, theme, queue, favorites, playlists and the resume position are restored; the window reopens where you left it.
- [ ] `musicterm --status`, `--play-pause`, `--next` work from another terminal; launching a second copy brings the first forward.
- [ ] Unplug a laptop below 20 % (or set Battery saver to On): frame rate drops and the visualizer pauses.

## Fedora only
- [ ] `ffmpeg -version` works; a `.m4a` and a `.flac` both play.
- [ ] Rename `ffmpeg` temporarily: the app still starts and pressing play shows the install hint instead of crashing.
- [ ] Wayland session: the window appears (via XWayland) and stays on top; X11 session: same.
- [ ] `pactl info` shows PipeWire; if not, `pw-cat` or `aplay` fallback still plays.
- [ ] A custom GNOME shortcut bound to `musicterm --play-pause` toggles playback.

## Windows only
- [ ] `.mp3`, `.m4a` (Media Foundation), `.flac`, `.wma` play.
- [ ] `musicterm --status` prints in the terminal you launched it from.
- [ ] `MUSICTERM_BACKEND=ffmpeg` (with ffmpeg on PATH) switches to the ffmpeg backend.
