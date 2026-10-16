# Troubleshooting

Symptom on the left, cause on the right. **Read the cause before acting** - most entries here exist
because the obvious fix makes things worse, and almost all of them cost a session once already.

Whether you may touch the Editor at all is `.claude/rules/mcp-usage.md`, which loads every session
and keeps the short form of the traps below. This file is where the longer causes live.

## The Editor and `unity-mcp`

| Symptom | Cause |
|---|---|
| The server answers, but nothing it says matches this project | **It is another Editor.** Read `mcpforunity://instances` first - the instance on the other end may be a different Unity project entirely. |
| A test run started right after `refresh_unity` dies with "failed to initialize", or sits at 0 completed | **`refresh_unity` returns before the domain reload happens.** The reload restarts the managed side, including the test runner the job is waiting on. Read `mcpforunity://editor/state` and start the run only once `compilation.is_compiling` and `is_domain_reload_pending` are both false AND `last_domain_reload_after_unix_ms` is newer than the refresh. A `sleep` is not a substitute. |
| `job_id` comes back `Unknown job_id`, or the session "disconnected while awaiting command_result" | **The tracker lost the job; the Editor did not.** The run itself is almost always fine. Re-running on top of it is what actually hangs the Editor - use `clear_stuck`, then read the results from `TestResults.xml`. |
| `execute_code` fails on an ambiguous `System.Windows.Forms` | **Two assemblies with that simple name are loaded in the Editor domain.** It is also where the Addressables "share the simple name" warning comes from. Nothing to fix in this repository. |
| The console is empty, `read_console` filtered by `error`/`CS0` returns **nothing**, and `run_tests` says `total: 0` | **The assembly never compiled and the Editor is serving the last good `.dll`.** The real `error CS` lines are in `Library/Bee/tundra.log.json`, not in the console and not in `Editor.log`. Compare `Library/ScriptAssemblies/<Assembly>.dll`'s mtime against the source you just edited. **One failing assembly blocks the domain reload for all of them**, which is why the test count can look right while every test runs on old code. |
| A `.cs` written from outside the Editor never joins its assembly - `assetType: "Unknown"`, `instanceID: 0`, zero compile errors | **Unity generated a `.meta` but never imported the file.** Neither a force refresh, a `touch`, nor deleting the `.meta` recovers it. **Rename the file** (write it under a new name, delete the old pair): a new GUID puts it back in the assembly's source list. |
| An asset restored with `git checkout` goes bad again "on its own" | **The working tree and the Editor's loaded objects are two separate stores.** Unity keeps its own copy in memory and the next `AssetDatabase.SaveAssets()` - which any generator may call - writes it back over the restored file. After any `git checkout` of an `.asset`/`.prefab`/`.unity` while Unity is live, force-reimport that path immediately. The same applies to an `Edit`/`Write` against one. |
| A fresh icon-image reads back `null` although the `.svg` is there | **The `.svg` itself has to be force-reimported** before the generated sprite exists. |

## Tests

| Symptom | Cause |
|---|---|
| A PlayMode run right after a finished one matches zero tests, `success: true`, done in 5 seconds | **Known and roughly 50/50.** It is not the filter - the identical call works the second time. It also **overwrites `TestResults.xml` with an empty file**, so read results immediately after a run, never later. Fire the run twice and check `progress.total`. |
| A green suite against code that cannot possibly pass | **The run used a stale assembly.** `refresh_unity(mode: "force", compile: "request", wait_for_ready: true)` before `run_tests`, and check that the total moved. `resulting_state: "idle"` does not mean the new code is loaded. |
| The suite total **falls** after adding a fixture | **A `Write` landed on a file that already existed.** NUnit counts are static per method and `[TestCase]`; no service edit can remove tests, only losing source can. `git status` showing `M` rather than `??` is the tell. |
| A failing run returns no details at all | **That is the shape of a failure here.** A large details dump lands in a file - parse it there rather than in the conversation. |
| `RuleAnalyzerPoolTests` fails on a `StackOverflow` | **Too many runs in one Editor session**, not the diff. Restart the Editor. |
| `ValidationParityTests` fails on `maze` | **Stale baseline data**, not the diff - the baselines predate the current corpus. Compare mtimes before investigating. |
| A Broad run burns ~180 s per case in `Core.Tests` | **`UnityTest` coroutines stall while the Editor is unfocused.** Narrow the run, or ask the author to focus the Editor. |
| A corpus PlayMode run cannot be stopped, and every later run answers "busy" | **Exiting Play mode does not release the case.** Those runs belong in a ParrelSync clone (which needs its `TestLevels` junction and a domain reload, or `total: 0` passes silently). |
| The corpus run dies mid-way and the wreckage looks like unrelated test failures | **A `.cs` was edited while it ran**, and the recompile killed it. Never edit `.cs` during a corpus run. |
| No Editor is connected at all | The SDK still tests headless: `dotnet test` on `BH.SDK.Tests.csproj`, not `BH.SDK.csproj`. See `Docs/TESTING.md`. |

## Scripted edits to files

| Symptom | Cause |
|---|---|
| A `.cs` edit is simply not in the file afterwards, and nothing reported an error | **The Rider post-edit hook can write back a pre-edit copy of the file.** It also strips trailing newlines and re-wraps comments. `grep` for what you wrote after editing; for multi-hunk changes, patch bytes instead. |
| A multi-line scripted patch matches nothing | **This repository mixes CRLF and LF, file by file, in the same folder** - and BOMs vary the same way. Read bytes, detect the file's own newline, translate both search and replacement, and preserve the BOM the file had. A single-line replacement always works, which is what makes the multi-line case a surprise. |
| A localization key silently disappears after a scripted rewrite | **A BOM was stamped where there was none** (`utf-8-sig` on write). Preserve what the file had; do not add one. |
| A `.uxml` element vanishes, `LoadAssetAtPath` still returns non-null, Unity logs nothing | **`--` inside an XML comment** makes the file not well-formed, and this project's comment style names USS tokens (`--radius-panel`) constantly. Write the token without its dashes, and parse every `.uxml` after editing it. |
| A rewritten `project://` reference in a `.uxml` comes out mangled | **A regex over the URL ate the closing `&quot;`**, and names with spaces fare worst. |
| A long heredoc writes nothing and reports nothing | **Bash heredocs break here on quoting.** Use `Write`, or a python script in the scratchpad. |
| `Import Strings` refuses with `<file>:<line>: ...` | **The string YAML is a strict subset.** Only `# comment`, `key: "…"` and `key: \|-` with two-space-indented lines are read; fix that line, or edit the table and Export. See the `localization-sync` skill. |

## Builds

| Symptom | Cause |
|---|---|
| A `*_Debug` (development) Windows build exits with code 1 right after `Direct3D: ... Driver:` in `Player.log`, no crash dump, while the Release build of the same code starts | **The D3D12 debug layer a development build ships, `D3D12/d3d12SDKLayers.dll`.** With it in place the process dies before any managed code runs (the log never reaches `Initializing input`); renamed away, or with `-force-d3d11`, the same build starts. Measured on 2026-10-14 (`WIN_STEAM_Debug gv1.3.0`, RTX 4060 Ti, driver 32.0.15.9579). Not the game's code, so nothing in the repository changes: launch a development build with `-force-d3d11`, or delete that one file from its output. |
| Every level text on Android throws `InvalidOperationException` from UniText, "Embedded font source '...' is not cached yet and its payload can only be fetched on the main thread" and "No loaded content provides 'unitext/fonts/payload/...'", the error window comes back after each one, and the text draws nothing | **A Patch build (Build Settings, "Patch" / "Patch And Run").** UniText skips its font payload under `BuildOptions.PatchPackage`, so the device has no `assets/UniText/Fonts/catalog.bin` (the app's `pram-shadow-files/assets` lacks the folder) and every embedded font, NotoSans for a level text's default font among them, has nowhere to load from. Seen on 2026-10-16 (Redmi Note 12 Pro, a fresh Patch And Run install) during the stress test's text sweeps. Not the game's code: build and install without Patch. |
