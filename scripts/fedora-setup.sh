#!/usr/bin/env bash
# MusicTerm: set up, build and (optionally) install on Fedora.
#
#   scripts/fedora-setup.sh              install packages, build, run the tests
#   scripts/fedora-setup.sh --install    ...and install to ~/.local (launcher + menu entry)
#   scripts/fedora-setup.sh --full-codecs  swap ffmpeg-free for RPM Fusion's ffmpeg (every codec)
#   scripts/fedora-setup.sh --no-sudo    skip the package step (you installed the packages yourself)
set -euo pipefail

cd "$(dirname "$0")/.."
INSTALL=0; FULL=0; SUDO=1
for a in "$@"; do
  case "$a" in
    --install) INSTALL=1 ;;
    --full-codecs) FULL=1 ;;
    --no-sudo) SUDO=0 ;;
    -h|--help) sed -n '2,8p' "$0"; exit 0 ;;
    *) echo "Unknown option: $a" >&2; exit 2 ;;
  esac
done

say() { printf '\n\033[1;36m==>\033[0m %s\n' "$*"; }

if ! command -v dnf >/dev/null 2>&1; then
  echo "This script is for Fedora (dnf). On other distributions install: .NET 9 SDK, ffmpeg, PipeWire/PulseAudio." >&2
  exit 1
fi

if [ "$SUDO" -eq 1 ]; then
  say "Checking packages"
  need=()
  # Only ask dnf for what is really missing, so nothing already installed (or deliberately swapped) is touched.
  for p in pipewire-pulseaudio pulseaudio-libs fontconfig libicu libX11 libXrandr libXcursor libXi libSM libICE \
           dejavu-sans-mono-fonts xdg-utils xdg-desktop-portal xdg-desktop-portal-gtk; do
    rpm -q "$p" >/dev/null 2>&1 || need+=("$p")
  done
  # .NET 9 SDK: any existing 9.x SDK (Fedora's or Microsoft's) is fine.
  if ! { command -v dotnet >/dev/null 2>&1 && dotnet --list-sdks 2>/dev/null | grep -q '^9\.'; }; then
    need+=(dotnet-sdk-9.0)
  fi
  # ffmpeg: ANY provider works (Fedora's ffmpeg-free or RPM Fusion's ffmpeg). Never install ffmpeg-free next to ffmpeg: they conflict.
  if ! command -v ffmpeg >/dev/null 2>&1; then
    need+=(ffmpeg-free)
  else
    echo "ffmpeg already present: $(ffmpeg -version 2>/dev/null | head -1)"
  fi

  if [ "${#need[@]}" -gt 0 ]; then
    say "Installing: ${need[*]}"
    sudo dnf install -y "${need[@]}"
  else
    echo "All required packages are already installed."
  fi

  if [ "$FULL" -eq 1 ]; then
    if rpm -q ffmpeg-free >/dev/null 2>&1; then
      say "Enabling RPM Fusion and swapping to the full ffmpeg"
      sudo dnf install -y "https://mirrors.rpmfusion.org/free/fedora/rpmfusion-free-release-$(rpm -E %fedora).noarch.rpm"
      sudo dnf swap -y ffmpeg-free ffmpeg --allowerasing
    else
      echo "You already have a non-free-limited ffmpeg (not ffmpeg-free): nothing to swap."
    fi
  fi
fi

command -v dotnet >/dev/null || { echo "dotnet not found. Install dotnet-sdk-9.0 (or re-run without --no-sudo)." >&2; exit 1; }
command -v ffmpeg >/dev/null || echo "WARNING: ffmpeg not found: the app starts, but cannot play audio until you install it." >&2

say "Building"
dotnet build MusicTerm.sln -c Release

say "Running the test suite"
dotnet run --project tests/MusicTerm.Tests -c Release

if [ "$INSTALL" -eq 1 ]; then
  APP="$HOME/.local/share/musicterm/app"
  BIN="$HOME/.local/bin"
  say "Installing to $APP"
  rm -rf "$APP"; mkdir -p "$APP" "$BIN" "$HOME/.local/share/applications" "$HOME/.local/share/icons/hicolor/scalable/apps"
  dotnet publish src/MusicTerm/MusicTerm.csproj -c Release -r linux-x64 --self-contained false -o "$APP"
  ln -sf "$APP/musicterm" "$BIN/musicterm"
  cp packaging/musicterm.svg "$HOME/.local/share/icons/hicolor/scalable/apps/musicterm.svg"
  sed "s|^Exec=.*|Exec=$APP/musicterm|" packaging/musicterm.desktop > "$HOME/.local/share/applications/musicterm.desktop"
  command -v update-desktop-database >/dev/null && update-desktop-database "$HOME/.local/share/applications" || true
  say "Installed. Launch it from the app menu, or run: musicterm   (make sure ~/.local/bin is on your PATH)"
else
  say "Done. Run it with:  dotnet run --project src/MusicTerm -c Release"
fi
