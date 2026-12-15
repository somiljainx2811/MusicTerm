#!/usr/bin/env bash
# Run the whole automated test suite (logic, rendering, every screen, the Linux ffmpeg backend).
set -euo pipefail
cd "$(dirname "$0")/.."
dotnet run --project tests/MusicTerm.Tests -c Release -- "$@"
