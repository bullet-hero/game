# Troubleshooting

Symptom on the left, cause on the right. **Read the cause before acting** - most entries here exist
because the obvious fix makes things worse, and almost all of them cost a session once already.

Whether you may touch the Editor at all is `Docs/AgentRules/mcp-usage.md`, linked from root `AGENTS.md`
and keeps the short form of the traps below. This file is where the longer causes live.

## The Editor and `unity-mcp`

| Symptom | Cause |
|---|---|
| The server answers, but nothing it says matches this project | **It is another Editor.** Read `mcpforunity://instances` first - the instance on the other end may be a different Unity project entirely. |
| A test run started right after `refresh_unity` dies with "failed to initialize", or sits at 0 completed | **`refresh_unity` returns before the domain reload happens.** The reload restarts the managed side, including the test runner the job is waiting on. Read `mcpforunity://editor/state` and start the run only once `compilation.is_compiling` and `is_domain_reload_pending` are both false AND `last_domain_reload_after_unix_ms` is newer than the refresh. A `sleep` is not a substitute. |
| `job_id` comes back `Unknown job_id`, or the session "disconnected while awaiting command_result" | **The tracker may have lost a run that the Editor still owns.** Do not submit another run. Check fresh Editor state and read the intended run's `TestResults.xml`; clear only a confirmed orphaned tracker record after no live run remains. See `Docs/TESTING.md`, "Lost jobs, initialization failures and polling". |
| `execute_code` fails on an ambiguous `System.Windows.Forms` | **Two assemblies with that simple name can be loaded in the Editor domain.** In October 2026 the CodeDom path needed references deduplicated by assembly simple name, not file path. Inspect the resolved `com.coplaydev.unity-mcp` pin before changing it; the current manifest uses CoplayDev's `beta`, so the old instruction to restore a particular fork URL is obsolete. Do not patch `Library/PackageCache`. The related Addressables warning names the same collision; it does not prove an asmdef-name collision or the cause of a different failure. |
| The console is empty, `read_console` filtered by `error`/`CS0` returns **nothing**, and `run_tests` says `total: 0` | **The assembly never compiled and the Editor is serving the last good `.dll`.** The real `error CS` lines are in `Library/Bee/tundra.log.json`, not in the console and not in `Editor.log`. Compare `Library/ScriptAssemblies/<Assembly>.dll`'s mtime against the source you just edited. **One failing assembly blocks the domain reload for all of them**, which is why the test count can look right while every test runs on old code. |
| A `.cs` written from outside the Editor never joins its assembly - `assetType: "Unknown"`, `instanceID: 0`, zero compile errors | **A generated `.meta` does not prove a successful script import.** Compare a working sibling, `CompilationPipeline.GetAssemblyNameFromScriptPath` and the loaded type. Renaming recovered one 2026-09 incident after force refresh failed; treat that as a targeted Unity asset operation, preserve metadata through the authorized workflow, and never delete or invent `.meta` files as a generic repair. |
| An asset restored with `git checkout` goes bad again "on its own" | **The working tree and the Editor's loaded objects are two separate stores.** Unity keeps its own copy in memory and the next `AssetDatabase.SaveAssets()` - which any generator may call - writes it back over the restored file. After any `git checkout` of an `.asset`/`.prefab`/`.unity` while Unity is live, force-reimport that path immediately. The same applies to an `Edit`/`Write` against one. |
| A fresh icon-image reads back `null` although the `.svg` is there | **The `.svg` itself has to be force-reimported** before the generated sprite exists. |

## Tests

| Symptom | Cause |
|---|---|
| A PlayMode run right after a finished one matches zero tests, `success: true`, done in 5 seconds | **Observed intermittently on 2026-09-12.** It can overwrite `TestResults.xml` with an empty result. Preserve results immediately; after checking that no run remains active, retry once and verify nonzero discovery. A second empty result needs import/filter/corpus diagnosis. |
| A green suite against code that cannot possibly pass | **The run used a stale assembly.** `refresh_unity(mode: "force", compile: "request", wait_for_ready: true)` before `run_tests`, and check that the total moved. `resulting_state: "idle"` does not mean the new code is loaded. |
| The suite total **falls** after adding a fixture | **A `Write` landed on a file that already existed.** NUnit counts are static per method and `[TestCase]`; no service edit can remove tests, only losing source can. `git status` showing `M` rather than `??` is the tell. |
| A failing run returns no details at all | **That is the shape of a failure here.** A large details dump lands in a file - parse it there rather than in the conversation. |
| Only `RuleAnalyzerPoolTests.TestGraphDeeperThanPool` / `TestPoolKeepsAllocatedBuffers` fail on a `StackOverflow` after repeated runs | **The static fixture analyzer retains a grown pool.** Its next depth is derived from that pool, so repeated runs can grow the recursive test graph. Check the actual reload timestamp and reproduce in a fresh domain before attributing it to the diff. An Editor restart is an author action, not an automatic repair. |
| `ValidationParityTests` fails on `maze` | **The corpus and stored baseline may have different provenance.** Compare mtimes and `.txt.actual`; also inspect relevant code changes. The first mismatching level says nothing about the rest. Keep the generated/reflective comparison; baseline replacement follows the reviewed corpus procedure in `Docs/TESTING.md`. |
| A Broad run burns ~180 s per coroutine case in `Core.Tests` while unfocused | **Observed 2026-09-10; focus-throttled ticking was suspected, not proven.** Focus the Editor and inspect the live run before retrying. Keep the selected testing scope explicit. |
| A corpus PlayMode run cannot be stopped, and every later run answers "busy" | **Exiting Play mode does not release the case.** Those runs belong in a ParrelSync clone (which needs its `TestLevels` junction and a domain reload, or `total: 0` passes silently). |
| A run dies or restarts after a `.cs` write | **The resulting reload can kill a PlayMode run or restart EditMode from zero.** Wait for the owned run and domain state to settle; do not queue a second run. |
| No Editor is connected at all | The SDK still tests headless: `dotnet test` on `BH.SDK.Tests.csproj`, not `BH.SDK.csproj`. See `Docs/TESTING.md`. |

### A queued run survives an Editor restart

The Unity MCP server is a separate process and may retain queued commands after an Editor exits.
In a September 2026 incident, duplicate run requests were delivered to the next Editor connection
and hung it at startup. A restart loop alone did not prove project corruption. First inspect the
owned run and connection state; if a confirmed stale queue requires process recovery, coordinate
closing the affected Editor and stopping its identified server with the author. Do not kill another
project's Editor or server, and do not infer permission from this recovery description.

## Serialized assets and UI Toolkit

An on-disk restoration and a live Unity object are separate stores. After an authorized asset
restoration, synchronously force-reimport that path and read through the Editor before testing it;
an in-memory derived cache can remain stale too. For a field edit, use the authorized Editor
serialization workflow and compare the saved bytes. Reflect a serialized enum before treating its
integer as an ordinal: `Unity.Android.Types.DebugSymbolLevel` was observed with nonzero, noncontiguous
members, so zero was not an "off" value.

An importer obtained immediately after `SaveAndReimport()` can still be the old instance within
the same call. Compare the saved `.meta` as evidence, or read the importer in a later call. This
does not authorize hand-writing metadata. Importer reserialization can also produce a larger
version/platform-data diff than the intended field; inspect the whole diff.

For a new SVG reference, reimport the affected SVG before the UXML/USS, then inspect the actual
element. If reimport does not help, test the element type: September 2026 `Tab.icon-image` warnings
persisted while the same SVG worked as `background-image` and Button icons worked. That incident is
not evidence that every unresolved icon has the wrong GUID or fileID.

Parse UXML as XML after editing it. `--` inside a comment is invalid even when it names a USS token;
a non-null `VisualTreeAsset` and a partial cloned tree do not establish that the file is well-formed.
An inline style reading as `StyleKeyword.Null` on a clone also did not prove the declaration absent
in the observed importer path; check the markup and resolved layout. When rewriting `project://`
URLs, preserve XML entities such as `&quot;` and reconstruct fragments from the complete path,
including spaces. Validate both XML and the reference rather than trusting a broad URL regex.

For squashed decorated buttons, inspect children before changing USS: a Button measures its own
text only while a leaf. `Docs/Architecture/SHARED_UI.md`, "Busy button", explains the temporary
spinner and pinned-size solution. Tooltips need the runtime router and view in
`Docs/Architecture/HINTS_AND_TOOLTIPS.md`; the markup property alone is only data. A clipping or
scaling defect that changes with camera post-processing belongs to
`Docs/Issues/UI_OVERLAY_HISTORY.md`, not to a speculative rewrite of the UI tree.

## Scripted edits to files

| Symptom | Cause |
|---|---|
| A `.cs` edit is simply not in the file afterwards, and nothing reported an error | **Check the file and diff after every automated formatter.** A legacy Rider post-edit hook was observed reverting edits, removing final newlines and restyling whole files in September/October 2026. That client-specific hook is not assumed to be installed in every agent. The checked-in `.DotSettings` remain the style authority. |
| A multi-line scripted patch matches nothing | **This repository mixes CRLF and LF, file by file, in the same folder** - and BOMs vary the same way. Read bytes, detect the file's own newline, translate both search and replacement, and preserve the BOM the file had. A single-line replacement always works, which is what makes the multi-line case a surprise. |
| A localization key silently disappears after a scripted rewrite | **A BOM was stamped where there was none** (`utf-8-sig` on write). Preserve what the file had; do not add one. |
| A `.uxml` element vanishes, `LoadAssetAtPath` still returns non-null, Unity logs nothing | **`--` inside an XML comment** makes the file not well-formed, and this project's comment style names USS tokens (`--radius-panel`) constantly. Write the token without its dashes, and parse every `.uxml` after editing it. |
| A rewritten `project://` reference in a `.uxml` comes out mangled | **A regex over the URL ate the closing `&quot;`**, and names with spaces fare worst. |
| A long shell payload fails on quoting or writes unexpected backslashes | **Check shell parsing before debugging the target program.** A legacy client mishandled quoted heredocs; prefer the native patch tool or a script file for long payloads and verify the resulting bytes. |
| `Import Strings` refuses with `<file>:<line>: ...` | **The string YAML is a strict subset.** Only `# comment`, `key: "…"` and `key: \|-` with two-space-indented lines are read; fix that line, or edit the table and Export. See the `localization-sync` skill. |

## Builds

| Symptom | Cause |
|---|---|
| A `*_Debug` (development) Windows build exits with code 1 right after `Direct3D: ... Driver:` in `Player.log`, no crash dump, while the Release build of the same code starts | **The D3D12 debug layer a development build ships, `D3D12/d3d12SDKLayers.dll`.** With it in place the process dies before any managed code runs (the log never reaches `Initializing input`); renamed away, or with `-force-d3d11`, the same build starts. Measured on 2026-10-14 (`WIN_STEAM_Debug gv1.3.0`, RTX 4060 Ti, driver 32.0.15.9579). Not the game's code, so nothing in the repository changes: launch a development build with `-force-d3d11`, or delete that one file from its output. |
| Every level text on Android throws `InvalidOperationException` from UniText, "Embedded font source '...' is not cached yet and its payload can only be fetched on the main thread" and "No loaded content provides 'unitext/fonts/payload/...'", the error window comes back after each one, and the text draws nothing | **A Patch build (Build Settings, "Patch" / "Patch And Run").** UniText skips its font payload under `BuildOptions.PatchPackage`, so the device has no `assets/UniText/Fonts/catalog.bin` (the app's `pram-shadow-files/assets` lacks the folder) and every embedded font, NotoSans for a level text's default font among them, has nowhere to load from. Seen on 2026-10-16 (Redmi Note 12 Pro, a fresh Patch And Run install) during the stress test's text sweeps. Not the game's code: build and install without Patch. |
