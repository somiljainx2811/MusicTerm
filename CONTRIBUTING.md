# Contributing

MusicTerm is **all rights reserved** (see the copyright section of the README). Contributions are welcome only after
you have agreed with the owner that your contribution may be included and relicensed as part of the project: open an
issue first and wait for a go-ahead. Pull requests without that agreement may be closed.

## Setup
```bash
scripts/fedora-setup.sh          # Fedora      (or scripts\windows-setup.ps1 on Windows)
git config commit.template .gitmessage
```

## The loop
1. Open or pick an issue; say you are working on it.
2. Branch from `main`: `feat/short-name`, `fix/short-name`, `docs/...`, `chore/...`.
3. Make small, focused commits using [Conventional Commits](https://www.conventionalcommits.org): `feat: add Large window size`.
4. Run the tests: `dotnet run --project tests/MusicTerm.Tests -c Release`. New behaviour needs a test; a bug fix needs a test that failed before.
5. Update `CHANGELOG.md` (under *Unreleased*), the README or in-app Help if keys or behaviour changed, and re-render screenshots if a screen changed (`scripts/make-screenshots.sh`).
6. Open a pull request. CI must be green. Squash-merge keeps `main` linear.

## Where things go
- **Logic** goes in `src/MusicTerm.Core` and must stay free of Avalonia, NAudio and TagLib; this is what keeps it testable on any OS.
- **Windowing, native pickers and the Windows audio backend** go in `src/MusicTerm`.
- A new screen implements `IMode`, is registered in `ModeManager`, and gets a test that drives it with key presses and asserts on the screen text.

## Style
`.editorconfig` is authoritative. Prefer clear names over comments; comment the *why*.
