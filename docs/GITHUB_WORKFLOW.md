# GitHub workflow

How MusicTerm is developed, reviewed, released and kept healthy. It is a **trunk-based** flow: one protected
`main` branch that always builds and passes its tests, short-lived branches, and releases cut from tags.

```mermaid
flowchart LR
  I["Issue<br/>labelled and triaged"] --> B["Branch from main<br/>feat/ fix/ docs/"]
  B --> C["Small commits<br/>Conventional Commits"]
  C --> P["Pull request<br/>template checklist"]
  P --> CI{"CI gates<br/>tests on Ubuntu + Windows<br/>app builds, CodeQL"}
  CI -->|red| C
  CI -->|green| R["Review + squash merge"]
  R --> M[("main<br/>always releasable")]
  M --> T["Tag vX.Y.Z"]
  T --> REL["Release workflow<br/>verify, package, checksums"]
  REL --> GH["GitHub Release<br/>notes from CHANGELOG"]
```

## 1. One-time setup

```bash
# 1. create the repository and push (GitHub CLI: sudo dnf install gh ; gh auth login)
git init -b main
git add . && git commit -m "feat: initial import of MusicTerm 2.0"
gh repo create OWNER/MusicTerm --private --source . --push     # use --public when you are ready

# 2. let CI run once on main, so its check names exist, then apply the settings:
scripts/setup-github.sh OWNER/MusicTerm --dry-run
scripts/setup-github.sh OWNER/MusicTerm
```

Then do these by hand (they cannot be scripted from a file):

| Where | Do this |
| --- | --- |
| `.github/CODEOWNERS` | replace `@your-github-username` |
| `.github/ISSUE_TEMPLATE/config.yml` | replace `somiljainx2811/MusicTerm` |
| Settings → Code security | confirm *Dependabot alerts*, *Secret scanning* and *Private vulnerability reporting* are on |
| Settings → Actions → General | *Workflow permissions*: read-only by default (the workflows request more only where needed) |
| Settings → Branches (or Rulesets) | confirm the protection on `main` that the script created |
| README | add the CI badge (below) once you know your `somiljainx2811/MusicTerm` |

```markdown
[![CI](https://github.com/somiljainx2811/MusicTerm/actions/workflows/ci.yml/badge.svg)](https://github.com/somiljainx2811/MusicTerm/actions/workflows/ci.yml)
[![CodeQL](https://github.com/somiljainx2811/MusicTerm/actions/workflows/codeql.yml/badge.svg)](https://github.com/somiljainx2811/MusicTerm/actions/workflows/codeql.yml)
```

**Public or private?** The README says *all rights reserved*. A public repository lets others read and fork under GitHub's
terms, but gives them no licence to reuse the code. If you want that to be explicit, keep it private, or add a
`LICENSE` file that says so. Choose deliberately before the first push.

## 2. Branches

| Branch | Purpose | Rules |
| --- | --- | --- |
| `main` | always green and releasable | protected: pull request required, CI must pass, linear history, no force-push |
| `feat/<name>` | a feature | branch from `main`, delete after merge |
| `fix/<name>` | a bug fix | same |
| `docs/…`, `chore/…`, `ci/…` | everything else | same |
| `release/x.y` | **only if** you must patch an old version | branch from the tag, cherry-pick the fix, tag `x.y.z+1` |

Keep branches short-lived (days, not weeks) so merges stay trivial.

## 3. Commits and pull requests

- **Conventional Commits:** `feat: …`, `fix: …`, `docs: …`, `refactor: …`, `perf: …`, `test: …`, `build: …`, `ci: …`, `chore: …`. Add `!` or a `BREAKING CHANGE:` footer for incompatible changes. Enable the template: `git config commit.template .gitmessage`.
- **Pull requests are squash-merged**, so the PR title becomes the commit on `main`: write it as a Conventional Commit.
- One concern per PR. The template asks for tests, a changelog line and, if keys or screens changed, updated Help and screenshots.
- Link the issue with `Closes #123`.

## 4. What CI enforces

| Workflow | Runs | Gate |
| --- | --- | --- |
| `ci.yml` → *Core tests* | the 139-test suite on **Ubuntu and Windows** (Ubuntu also installs ffmpeg so the real decoder tests run) | required |
| `ci.yml` → *Build desktop app* | builds the solution and publishes the app on both OSes, uploads it as an artifact | required |
| `ci.yml` → *Screenshots* | re-renders the README screenshots and checks the file set is complete | advisory |
| `codeql.yml` | static security analysis on every PR and weekly | advisory, review alerts |
| `dependabot.yml` | weekly PRs for NuGet packages (Avalonia grouped) and GitHub Actions | review like any PR |

A pull request that touches audio output, the window or the Windows backend should also tick the relevant lines of
[`VERIFICATION.md`](VERIFICATION.md) by hand, because CI has no speakers or display.

## 5. Releases

Versions follow [SemVer](https://semver.org): `MAJOR` for incompatible changes (including saved-data format changes),
`MINOR` for features, `PATCH` for fixes.

```bash
# 1. on a branch: set <Version> in Directory.Build.props and rename "## Unreleased" in CHANGELOG.md to "## 2.1.0"
#    (add a fresh empty "## Unreleased" above it), open a PR titled "chore(release): 2.1.0", merge it
# 2. tag main and push the tag
git switch main && git pull
git tag -a v2.1.0 -m "MusicTerm 2.1.0"
git push origin v2.1.0
```

Pushing the tag triggers `release.yml`, which:

1. **verifies** the tag equals `<Version>` and that the changelog has a matching section (a wrong tag fails here, before anything is published), and runs the tests;
2. **packages** `linux-x64` (`.tar.gz`) and `win-x64` (`.zip`), each with the README, changelog and desktop-entry files;
3. writes `SHA256SUMS.txt`, and creates the GitHub Release with the changelog section as its notes.

Tags with a suffix (`v2.1.0-rc1`) become **pre-releases**. To fix a bad release: delete the release and tag
(`gh release delete v2.1.0 --cleanup-tag`), fix, and tag again; never reuse a published version for different bits.

## 6. Issues, triage and labels

- Issue forms collect version, OS, session type and audio details, so reports are actionable; blank issues are off.
- New issues get `needs-triage`. Triage = reproduce, add one `area:*` and any `platform:*` label, set a milestone, remove `needs-triage`.
- `good first issue` and `help-wanted` mark approachable work (only meaningful if you accept outside contributions; see `CONTRIBUTING.md`).
- Group planned work with **Milestones** named after versions (`2.1.0`) and, if you like, a **Project** board (Backlog → In progress → In review → Done).

## 7. Security

- Private reporting is enabled (see `SECURITY.md`); never discuss vulnerabilities in public issues.
- Dependabot alerts and security updates are on; CodeQL runs weekly.
- No secrets are needed by any workflow; the release job uses the built-in `GITHUB_TOKEN` with `contents: write` only in that workflow.
- Never commit `state.json`, `stats.json` or the library cache (they are in `.gitignore`); they contain your file paths.

## 8. Definition of done

- [ ] CI green on both operating systems
- [ ] Tests added or updated; a bug fix has a test that failed before
- [ ] `CHANGELOG.md` updated; README / in-app Help updated if keys or behaviour changed
- [ ] Screenshots re-rendered if a screen changed
- [ ] Manually checked on the affected OS if it touches audio or the window
- [ ] Reviewed (self-review of the diff counts for a solo project) and squash-merged

## 9. Cheat sheet

```bash
git switch -c feat/sleep-timer-presets             # start work
git add -p && git commit                           # commit in small pieces
git fetch origin && git rebase origin/main         # stay current (before opening the PR)
gh pr create --fill                                # open the PR from the template
gh pr checks --watch                               # wait for CI
gh pr merge --squash --delete-branch               # merge when green
git switch main && git pull                        # sync
gh release list                                    # see releases
```
