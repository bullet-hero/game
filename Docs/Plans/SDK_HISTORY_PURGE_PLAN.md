# SDK history purge

**Goal** - no commit or tag reachable on `bullet-hero/sdk` contains a file of the Afterbeat interop
module; `bullet-hero/game` points at the rewritten SDK history everywhere; every commit hash written in
this repo and in `DocsPublic` resolves again.

## Context

The author of Afterbeat asked for the interop to be removed from the history completely, not only
from HEAD. HEAD is already clean (`37c2e56 remove all integrations` in the SDK, `7cb18784` here), so
this plan only rewrites history.

**Every script this plan runs is ready and was dry-run on 2026-10-03** against local bare clones of
both repos (no push): every check passed. They live outside every repo, in
`C:\Projects\Unity\history-rewrite\` (`$W`):

| File | Does |
|---|---|
| `rewrite_sdk.sh` | refuses if the kept history has module files, rewrites the SDK, runs seven checks |
| `remap_gitlinks.py` | finds the base and rewrites the game repo's SDK gitlinks through `sdk-commit-map.txt` |
| `verify_game.sh` | sixteen checks on the rewritten game clone |

### What is removed (decided by the author)

**The module's files and nothing else**, at every commit: `Interop/AfterBeat`,
`Interop/AB-DEFAULT-THEMES.md`, `Generators/Interop` (`ABLevelGenerator`),
`Generators/External/IAfterBeatLevelInput.cs`, `Generators/External/IABLevelInput.cs`,
`Tests/Interop/AfterBeat`, `Tests/Interop/AfterBeatKeyTests.cs`, each with its `.meta`.

**Kept as they are, by decision**: every mention in other files (comments, `CHANGELOG.md`,
`CLAUDE.md`, `TODO.md`, `Rules/*.cs` summaries naming `AB*` readers, `FrameOriginTests.cs` calling
`ABTimeMap`), the four `Tests/TestResults/*.trx`, and all commit messages. Also kept:
`Interop/InteropIssue.cs`, `InteropReport.cs`, `InteropSeverity.cs`,
`Tests/Interop/InteropReportTests.cs` - generic, and at HEAD.

Rewritten SDK commits between `cf8f7e5` and `37c2e56` no longer compile (files that used the removed
types stay). Accepted: what has to build is HEAD, and **HEAD's tree comes out byte-identical** -
`rewrite_sdk.sh` checks it.

### What was measured

- **SDK**: 315 commits, 26 tags (`sv0.5.5` ... `sv1.1.0`), branch `master` only, no merges, no
  `refs/pull/*`, 0 forks, public. The module arrives in `cf8f7e5` (2026-08-18). **127 commits and all
  26 tags change hash**; the 188 before `cf8f7e5` do not.
- **Game**: 582 commits, 40 tags, `master` only, no merges, private, no workflows. The SDK gitlink
  lives at **two paths** - `Assets/Plugins/BulletHeroSDK` before `371f739b`, `Assets/Plugins/BH.SDK`
  after - so `remap_gitlinks.py` matches by hash, not by path. **175 commits and 29 tags change**
  (`gv0.5.1` ... `gv1.1.0`); `gv0.0.0` ... `gv0.4.1` and `v0.1` keep theirs.
- **The root commit of both repos is GPG-signed by GitHub, and git-filter-repo drops signatures.**
  A whole-history rewrite changed EVERY hash in the first dry run, tags from before the module
  included. Both scripts rewrite only the range from the first affected commit (`--refs ... ^base`),
  which keeps the root and everything before the base byte-identical.
- **Released binaries carry the module**: both NuGet versions (`BulletHero.SDK` 1.0.0 and 1.1.0,
  listed) contain `BH.SDK.Interop.AfterBeat`, and so do the `BH.SDK.dll` assets of the GitHub Releases
  `sv1.0.0` and `sv1.1.0`. A git rewrite touches none of them - stage A6.
- **The SDK's `release.yml` runs on every pushed `sv*` tag** and publishes to NuGet. Force-pushing 26
  rewritten tags with it enabled can publish versions nuget.org never had (every `sv0.*`). It is
  disabled for the push - stage A3.

## Who does what

| Part | Who | When |
|---|---|---|
| A - the rewrite | **the author runs every command** | after the current work is committed and pushed, every other session stopped |
| B - hashes in this repo | a session in this project | after A5 |
| C - `DocsPublic` changelog hashes | a session in this project | after A5, independent of B |

Rule 2 holds: no step commits for the author.

## Part A - the rewrite (the author, Git Bash)

```bash
W=/c/Projects/Unity/history-rewrite
G="/c/Projects/Unity/Bullet Hero"
```

### A0. Preconditions

1. Every other session is stopped. Unity may stay open.
2. Everything is committed **and pushed** in the game repo, `Assets/Plugins/BH.SDK` and `DocsPublic`:
   `git status -sb` in each prints one line with no `ahead`; `git status --short` prints nothing.
3. `python -m pip install git-filter-repo`, then `python -m git_filter_repo --version` prints a hash.
   Always `python -m`, never a bare `git filter-repo`: there are two Pythons on PATH (3.10 first, 3.14
   second), and the one that installs the module must be the one that runs `remap_gitlinks.py`.
   `rewrite_sdk.sh` already calls `python -m git_filter_repo`.

### A1. Rewrite the SDK

```bash
cd $W
git clone --bare https://github.com/bullet-hero/sdk.git sdk.git
git -C sdk.git bundle create ../sdk-old.bundle --all
cd sdk.git && bash ../rewrite_sdk.sh
```

Expected: `base 265dddd6...`, seven lines starting `ok`, exit 0, `sdk-commit-map.txt` in `$W`. Any
`FAIL` - stop; the bare clone is disposable (`rm -rf sdk.git`, clone again), nothing has left the
machine.

### A2. Rewrite the game's gitlinks

```bash
cd $W
git clone --bare https://github.com/bullet-hero/game.git game.git
git -C game.git bundle create ../game-old.bundle --all
cd game.git && python ../remap_gitlinks.py && bash ../verify_game.sh
```

Expected: `base (kept as is): 5eaf03c1...`, `gitlink changes remapped: 97` (more if SDK pointer
commits were added since 2026-10-03), then sixteen `ok` lines, exit 0. `verify_game.sh` compares
against `$G`, which still holds the old history until A5.

### A3. Disable the SDK release workflow

GitHub, `bullet-hero/sdk` -> Actions -> `release` -> `...` -> **Disable workflow**. Check: it shows
"This workflow was disabled manually".

### A4. Push

```bash
cd $W/sdk.git
git remote add origin https://github.com/bullet-hero/sdk.git 2>/dev/null || true
git push --force origin 'refs/heads/*:refs/heads/*' 'refs/tags/*:refs/tags/*'
git ls-remote origin | grep -v HEAD | sort -k2 | diff - <(git show-ref | sort -k2) && echo "sdk pushed"

cd $W/game.git
git remote add origin https://github.com/bullet-hero/game.git 2>/dev/null || true
git push --force origin 'refs/heads/*:refs/heads/*' 'refs/tags/*:refs/tags/*'
git ls-remote origin | grep -v HEAD | sort -k2 | diff - <(git show-ref | sort -k2) && echo "game pushed"
```

If GitHub refuses a force push to `master`, a branch protection rule is on - lift it for the push and
restore it after. Then **re-enable** `release` (same menu) and check the Actions tab: the push started
no run.

### A5. Resync the working copies

```bash
cd "$G"
git fetch --force origin && git reset --hard origin/master
git tag -l | xargs git tag -d >/dev/null && git fetch --tags origin
cd Assets/Plugins/BH.SDK
git fetch --force origin && git tag -l | xargs git tag -d >/dev/null && git fetch --tags origin
cd "$G" && git submodule update --init Assets/Plugins/BH.SDK
for d in . Assets/Plugins/BH.SDK; do git -C "$d" reflog expire --expire=now --all && git -C "$d" gc --prune=now; done
```

Check: `git status` clean in both; `git -C Assets/Plugins/BH.SDK rev-parse HEAD` equals the hash in
`git ls-tree HEAD Assets/Plugins/BH.SDK`; `git -C Assets/Plugins/BH.SDK cat-file -t cf8f7e5` fails.
`Bullet Hero_clone_0` (ParrelSync) has no `.git` and needs nothing. Unity: no reimport expected - no
file at HEAD changed.

### A6. Outside git (the author)

1. **GitHub Support** (support.github.com -> "Remove data from a repository"): ask to purge cached
   views and unreachable objects of `bullet-hero/sdk`, attaching the first column of
   `sdk-commit-map.txt`. Until they act, the old commits stay reachable by hash.
2. **GitHub Releases** `sv1.0.0`, `sv1.1.0`: delete each `BH.SDK.dll` asset. The releases follow their
   moved tags by name.
3. **NuGet**: unlist `BulletHero.SDK` 1.0.0 and 1.1.0 (nuget.org -> Manage package -> Listing).
   Unlisted stays downloadable; full deletion only through nuget.org support ("Contact support",
   reason: a legal request from a third party). The next `sv` release is the first package without the
   module and needs nothing from this plan.
4. After B and C, and once the author of Afterbeat confirms: delete `$W` entirely, bundles included.

## Part B - hashes in this repo (session)

Starts after A5. Inputs: `$W/game-commit-map.txt`, `$W/sdk-commit-map.txt` (`old new` per line after a
header; only the rewritten range is listed).

### B1. Find every stale hash

Scratchpad script, run from the repo root. `git ls-files` does not descend into submodules, so
`DocsPublic` (Part C) is not scanned:

```python
import re, subprocess, pathlib
W = pathlib.Path(r"C:\Projects\Unity\history-rewrite")
def load(p):
    return {o: n for o, n in (l.split() for l in p.read_text().split("\n")[1:] if l.strip()) if o != n}
maps = {"game": load(W / "game-commit-map.txt"), "sdk": load(W / "sdk-commit-map.txt")}
hexre = re.compile(r"(?<![0-9a-fA-F])[0-9a-f]{7,40}(?![0-9a-fA-F])")
for f in subprocess.run(["git", "ls-files"], capture_output=True, text=True).stdout.split("\n"):
    p = pathlib.Path(f)
    if not f.endswith((".md", ".cs", ".yaml", ".yml", ".txt", ".json")) or not p.is_file():
        continue
    if f.endswith("SDK_HISTORY_PURGE_PLAN.md"):
        continue  # this plan quotes the OLD hashes on purpose
    for i, line in enumerate(p.read_text(encoding="utf-8", errors="replace").split("\n"), 1):
        for m in hexre.finditer(line):
            h = m.group(0)
            for name, mp in maps.items():
                hits = [o for o in mp if o.startswith(h)]
                if len(hits) == 1:
                    print(f"{f}:{i} {name} {h} -> {mp[hits[0]][:len(h)]}")
```

Predicted by the dry run (the real run may add lines for files written since):

- `.claude/skills/changelog/SKILL.md:250-252` - `70bc3b29`, `dfc8d5dc` (the `gv1.0.0` example)
- `Docs/Plans/FIXES_4_PLAN_COMPLETED.md:117` - `44963b48`
- `Docs/Plans/VERSIONS_PLAN_COMPLETED.md:369-373,380` - six game hashes
- `Docs/Plans/VIDEO_EXPORT_PLAN_COMPLETED.md:439` - SDK `9311b96`, `48cedbf`
- `Docs/Plans/ZIP_ARCHIVE_PLAN_COMPLETED.md:323-324` - `b4d91b8a`, `030b96d6`

Unchanged, must not be touched: `bd95692c` (`PrefabMaterializer.cs:382`, two `Docs/Issues/` files),
`8b9fd72b`, `8a063038`, `d04d7057`.

### B2. Replace

Each printed hash becomes the new one **at the same length**. Edit by hand: the files mix CRLF and LF,
and a scripted rewrite must keep each file's own newline and BOM. Closed plans are records, but a hash
in them is a pointer, not a measurement - it is updated like any other.

The changelog skill's example (`SKILL.md:250-252`) must end up equal to the `Commits:` line Part C
writes for `gv1.0.0`.

### B3. Verify

- Re-run B1: it prints nothing.
- Every hash B2 wrote resolves: `git rev-parse --verify <hash>^{commit}` (game) or
  `git -C Assets/Plugins/BH.SDK rev-parse --verify <hash>^{commit}` (SDK).
- Only `.md` files change; no test run is required.
- The author commits.

## Part C - `DocsPublic` changelog hashes (session)

Starts after A5. Independent of B.

### C1. What changes

The last line of every `DocsPublic/{en,ru,zh}/docs/5_changelog/gv-*.md` is the line the `changelog`
skill defines (the two commits the release was built from), e.g. ``Commits: game `X`, SDK `Y` ``,
worded per language. **29 tags x 3 languages = 87 pages** change: `gv0.5.1` ... `gv0.5.5`,
`gv0.6.0` ... `gv0.16.2`, `gv1.0.0`, `gv1.1.0`. `gv0.5.1`-`gv0.5.4` carry a game hash only - there is
no SDK gitlink at those tags. `gv0.0.0` ... `gv0.4.1` stay as they are.

### C2. Recompute from the tags, do not map

The skill's derivation is the source of truth:

- game: `git rev-parse --short=8 gvX.Y.Z^{commit}`
- SDK: the gitlink at the tag, whose **path differs by tag** (`Assets/Plugins/BulletHeroSDK` up to and
  including `gv1.0.0`, `Assets/Plugins/BH.SDK` from `gv1.1.0`):
  `git ls-tree -r gvX.Y.Z | awk '$1=="160000" && $4 ~ /SDK$/ {print substr($3,1,8)}'`

A scratchpad script reads the tag from each filename (`gv-1-1-0.md` -> `gv1.1.0`), computes both hashes
and replaces ONLY the hashes inside the last non-empty line, keeping the wording, the newline style and
the BOM state.

### C3. Verify

- Check-only mode of the same script: 0 mismatches over every page in all three languages, the 30
  untouched `gv0.0.0` ... `gv0.4.1` pages included.
- `git -C DocsPublic diff --stat`: only `5_changelog/gv-*.md`, exactly 87 files, one line each.
- The `en`, `ru` and `zh` page of one version carry identical hashes.
- The author commits and pushes `DocsPublic`, then commits the moved `DocsPublic` gitlink here.

## Out of scope

- **Mentions outside the module** - comments, docs, `.trx` results, commit messages. Kept by decision.
- **The game repo's own history of the importer UI**. Private, and the request was about the SDK; only
  its gitlinks change.
- **`DocsPublic` history** - 21 public commits mention Afterbeat. Not part of this request.
- **Shipped builds** of `gv1.0.0`/`gv1.1.0` contain the module in their `BH.SDK.dll`; only a new build
  replaces them.
- **Third-party clones** of the SDK cannot be reached.
- Raising `sv` - the next ordinary SDK release ships without the module by itself.
