#!/usr/bin/env bash
# Apply professional repository settings with the GitHub CLI (https://cli.github.com).
#
#   gh auth login
#   scripts/setup-github.sh OWNER/REPO            # labels, description, topics, security features, branch protection
#   scripts/setup-github.sh OWNER/REPO --dry-run  # print what would be done
#
# Safe to re-run. Branch protection needs the CI workflow to have run once, so the checks exist.
set -euo pipefail

REPO="${1:-}"; DRY=0
[ -n "$REPO" ] || { sed -n '2,9p' "$0"; exit 2; }
[ "${2:-}" = "--dry-run" ] && DRY=1
command -v gh >/dev/null || { echo "Install the GitHub CLI: sudo dnf install gh" >&2; exit 1; }

run() { if [ "$DRY" -eq 1 ]; then echo "[dry-run] $*"; else "$@"; fi; }
say() { printf '\n\033[1;36m==>\033[0m %s\n' "$*"; }

say "Description and topics"
run gh repo edit "$REPO" \
  --description "A tiny, themeable, terminal-style music player with synced lyrics for Fedora and Windows" \
  --enable-issues --enable-discussions=false --enable-wiki=false \
  --delete-branch-on-merge --enable-squash-merge --enable-merge-commit=false --enable-rebase-merge=false
run gh repo edit "$REPO" --add-topic music-player --add-topic dotnet --add-topic avalonia --add-topic fedora \
  --add-topic windows --add-topic lyrics --add-topic ffmpeg --add-topic pipewire --add-topic terminal-ui

say "Labels"
label() { run gh label create "$1" --repo "$REPO" --color "$2" --description "$3" --force; }
label bug                 d73a4a "Something is broken"
label enhancement         a2eeef "New feature or improvement"
label needs-triage        fbca04 "Not yet looked at"
label "good first issue"  7057ff "Small and well-defined"
label help-wanted         008672 "Extra attention is welcome"
label dependencies        0366d6 "Dependency updates"
label platform:fedora     f5a525 "Fedora / Linux specific"
label platform:windows    51a2da "Windows specific"
label area:audio          3ed68c "Playback, EQ, backends"
label area:lyrics         9b6bff "Lyrics, parsing, search"
label area:ui             5468f0 "Screens, themes, window"
label area:library        c5def5 "Library, playlists, stats"
label breaking            b60205 "Breaks existing behaviour"
label wontfix             ffffff "Will not be worked on"

say "Security features"
run gh api -X PUT "repos/$REPO/vulnerability-alerts" --silent || true
run gh api -X PUT "repos/$REPO/automated-security-fixes" --silent || true
run gh api -X PUT "repos/$REPO/private-vulnerability-reporting" --silent || true

say "Branch protection for main (pull request + green CI, linear history, no force-push)"
if [ "$DRY" -eq 1 ]; then
  echo "[dry-run] PUT repos/$REPO/branches/main/protection"
else
  gh api -X PUT "repos/$REPO/branches/main/protection" --input - <<JSON
{
  "required_status_checks": {
    "strict": true,
    "contexts": [
      "Core tests (ubuntu-latest)",
      "Core tests (windows-latest)",
      "Build desktop app (ubuntu-latest)",
      "Build desktop app (windows-latest)"
    ]
  },
  "enforce_admins": false,
  "required_pull_request_reviews": {
    "required_approving_review_count": 0,
    "dismiss_stale_reviews": true,
    "require_code_owner_reviews": false
  },
  "restrictions": null,
  "required_linear_history": true,
  "allow_force_pushes": false,
  "allow_deletions": false,
  "required_conversation_resolution": true
}
JSON
fi

say "Done. Remaining manual steps are in docs/GITHUB_WORKFLOW.md (section 'One-time setup')."
