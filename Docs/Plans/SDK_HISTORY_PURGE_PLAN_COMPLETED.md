# SDK history purge

**Goal** - no commit or tag reachable on `bullet-hero/sdk` contains a file of the Afterbeat interop
module; `bullet-hero/game` points at the rewritten SDK history everywhere; `BH.SDK.dll` still builds at
`sv1.0.0` and `sv1.1.0`; every commit hash written in this repo and in `DocsPublic` resolves again.

**Status: executed 2026-10-03, git side complete.** What is left is outside git and the author's
(section "Left for the author"). Nothing here is to be run again - the scripts rewrite history, and
on an already rewritten history they would only produce new hashes for the same content.

## Context

The author of Afterbeat asked for the interop to be removed from the history completely, not only
from HEAD. HEAD was already clean (`37c2e56 remove all integrations` in the SDK, `7cb18784` in the
game; both hashes are pre-rewrite), so only history was rewritten.

### What was removed (decided by the author)

**The module's files and nothing else**, at every commit: `Interop/AfterBeat`,
`Interop/AB-DEFAULT-THEMES.md`, `Generators/Interop` (`ABLevelGenerator`),
`Generators/External/IAfterBeatLevelInput.cs`, `Generators/External/IABLevelInput.cs`,
`Tests/Interop/AfterBeat`, `Tests/Interop/AfterBeatKeyTests.cs`, each with its `.meta`.

**Kept as they are, by decision**: every mention in other files (comments, `CHANGELOG.md`,
`CLAUDE.md`, `TODO.md`, `Rules/*.cs` summaries naming `AB*` readers), the four
`Tests/TestResults/*.trx`, all commit messages, and `Interop/InteropIssue.cs`, `InteropReport.cs`,
`InteropSeverity.cs`, `Tests/Interop/InteropReportTests.cs` (generic, at HEAD).

**`BH.SDK.dll` builds at the rewritten `sv1.0.0` and `sv1.1.0`** with zero errors and zero warnings,
and contains no `Interop.AfterBeat` - the module was self-contained. **The test project does NOT
build at those tags** (`Tests/FrameOriginTests.cs` and `Tests/Generators/GeneratorSweepTests.cs`
use removed types); accepted by the author - only the DLL has to build. HEAD's tree came out
byte-identical, so HEAD builds and tests as before.

## How it was done

Scripts in `C:\Projects\Unity\history-rewrite\`, outside every repo:

| File | Did |
|---|---|
| `rewrite_sdk.sh` | git-filter-repo `--invert-paths` over the module paths, from `cf8f7e5^` on; nine checks |
| `verify_sdk_builds.sh` | `dotnet build BH.SDK.csproj` at both tags, `BH.SDK.Roslyn.dll` taken from the local LFS cache |
| `remap_gitlinks.py` | rewrote every SDK gitlink in the game through `sdk-commit-map.txt`, matched by hash |
| `verify_game.sh` | eighteen checks on the rewritten game |

Facts that shaped them, all measured:

- **The root commit of both repos is GPG-signed by GitHub, and git-filter-repo drops signatures.** A
  whole-history rewrite changed every hash, tags from before the module included. Both rewrites were
  limited to the range from the first affected commit (`--refs ... ^base`): SDK base `265dddd6`
  (`cf8f7e5^`), game base `5eaf03c1`. Everything before them is byte-identical, root signature too.
- **The game's SDK gitlink lived at two paths** - `Assets/Plugins/BulletHeroSDK` before `371f739b`,
  `Assets/Plugins/BH.SDK` after - hence matching by hash.
- `--prune-empty never` kept the SDK rewrite 1:1, so every old gitlink had exactly one new target.
- **Authorship is untouched**: the sorted list of author, committer and both dates of every commit is
  identical before and after in both repos, and neither history contains a `Co-Authored-By:`,
  `Claude-Session:` or anthropic trailer. Both are checks in the scripts.
- **10 of the SDK's 13 LFS objects were missing on GitHub** (among them `BH.SDK.Roslyn.dll` of
  `sv1.0.0`), so `sv1.0.0` could not be built from a clone even before the rewrite. All were in the
  local cache; `git lfs push --all origin` restored them, the LFS batch API reports 0 missing.
- **`release.yml` publishes to NuGet on every pushed `sv*` tag.** It was disabled for the force push
  and re-enabled after; the push started no run.

Result: SDK - 128 commits and all 26 `sv*` tags rewritten, 316 commits total. Game - 177 commits and
29 tags (`gv0.5.1` ... `gv1.1.0`) rewritten, `gv0.0.0` ... `gv0.4.1` and `v0.1` unchanged. Old
histories are in `sdk-old.bundle` and `game-old.bundle` until the folder is deleted.

## Hashes that moved

- **This repo**: `.claude/skills/changelog/SKILL.md` (the `gv1.0.0` example, now `c4bcbaea` /
  `7bd90ff0`), `FIXES_4_PLAN_COMPLETED.md`, `VERSIONS_PLAN_COMPLETED.md` (six),
  `VIDEO_EXPORT_PLAN_COMPLETED.md`, `ZIP_ARCHIVE_PLAN_COMPLETED.md`. After the edit, no file holds a
  hash that either commit map rewrote.
- **`DocsPublic`**: the `Commits:` line of 87 changelog pages (29 versions x en/ru/zh), recomputed
  from the tags by the `changelog` skill's own derivation; all 219 hashes on those pages resolve.
- **Deviation from the derivation, on purpose**: `gv0.5.5` and `gv0.6.0` have NO SDK gitlink at their
  tag (the `c3884005` index accident), yet their pages always carried an SDK hash - the `sv0.5.5` /
  `sv0.6.0` tag commit. They now carry the rewritten tag commits, `284ff03a` and `29e6f26e`. A check
  that applies the derivation literally will flag these six pages; that is expected.

## Left for the author

1. Commit this repo (the five files above and this plan), then commit and push `DocsPublic`, then
   commit the moved `DocsPublic` gitlink here.
2. **GitHub Support** (support.github.com -> "Remove data from a repository"): purge cached views and
   unreachable objects of `bullet-hero/sdk`; attach the first column of `sdk-commit-map.txt`. Until
   then the old commits stay reachable by hash.
3. **GitHub Releases** `sv1.0.0`, `sv1.1.0`: replace each `BH.SDK.dll` asset with the one built from
   the rewritten tag by `verify_sdk_builds.sh` (`history-rewrite\builds\<tag>\bin~\Release\BH.SDK.dll`).
   The release notes mention nothing of the module and stay. From then on the release asset and the
   NuGet package of the same version are different builds.
4. **NuGet: unlist only, decided by the author.** A published version cannot be edited or
   re-pushed, so `BulletHero.SDK` 1.0.0 and 1.1.0 keep the module; unlisted, they drop out of search
   and resolution but stay downloadable by exact version. Deletion through nuget.org support was
   declined. `sv1.2.0` is the first package without the module.
5. Once the author of Afterbeat confirms: delete `C:\Projects\Unity\history-rewrite\` entirely,
   bundles included.

## Out of scope

- The game repo's own history of the importer UI - private, and the request was about the SDK.
- `DocsPublic` history - 21 public commits mention Afterbeat in their diffs.
- Shipped builds of `gv1.0.0`/`gv1.1.0` carry the module in their `BH.SDK.dll`.
- Third-party clones of the SDK.
