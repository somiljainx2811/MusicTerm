#!/usr/bin/env bash
# Re-render docs/screenshots/*.svg from the real UI code (no window, no audio device needed).
set -euo pipefail
cd "$(dirname "$0")/.."
dotnet run --project tools/ScreenshotGen -c Release -- docs/screenshots
