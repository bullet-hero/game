# MCP multi-instance: every running game is reachable, the client picks one

## Goal

With several Bullet Hero processes running at once, any MCP client sees all of them
(`instance_list`) and can work in any one (`instance_select`), while a single running game keeps
working exactly as today with no call and no config change.

## Context

- **Today one endpoint file decides everything.** The bridge (`Assets/Code/Services/Shared/Agent/
  AgentBridgeService.cs`, `StartListening`) writes `mcp/endpoint.json` under `persistentDataPath`
  (`BH.SDK.Agent.AgentEndpoint`, `FileNames.AgentDirectory` / `FileNames.AgentEndpointFile`). A
  second game overwrites it, so the last game to start is the only one a server can reach
  (`Docs/Architecture/LEVEL_MCP.md`, "Transport"). The server (`BH.MCP/BridgeClient.cs`) reads that
  one file on every connect.
- **The author decided (2026-10-12):**
  - The server stays **one stdio process per client**, spawned by the client. A shared server
    (HTTP, one process for every client and every game, as Unity MCP does) was rejected: it needs a
    running game or daemon to exist before the client connects, which kills `app_launch` when the game
    is down; a localhost HTTP listener reopens the DNS-rebinding surface raw TCP avoids
    (`LEVEL_MCP.md`, "Raw TCP, not HTTP"); and two AIs in one level break the badge, Stop and
    one-batch-one-undo model.
  - **Each game still takes one client at a time** (`busy` for a second). Unchanged.
  - Multi-instance comes from files: every game ALSO writes its own `mcp/instances/<pid>.json`.
- **What must not break:**
  - `endpoint.json` keeps being written and deleted exactly as today. It stays the default target,
    `GameLauncher.WaitForEndpointAsync` keeps waiting on it, and every client config already copied
    (`--endpoint <path to endpoint.json>`, `McpClientConfig`) keeps working unchanged.
  - The wire protocol does not change: no new bridge method, no new `AgentErrorCode`.
    `AgentProtocol.Version` is NOT raised, `BH.MCP.csproj` `<Version>` stays, no changelog entries
    (written at release time).
  - Not a model change (Rule 11): the endpoint file is machine-local and "not a versioned model"
    (`AgentEndpoint`'s own summary). No generation, snapshot or migrator.
- **The fixed-port setting** (`AgentLocalSettings.Port` non-zero) stays as is: a second game with the
  same fixed port fails to listen and its MCP status line already shows the error (`LastError`).
  Several games need port `0`, the default. Documented, not changed.
- Three repositories: the SDK submodule (`Assets/Plugins/BH.SDK`), the server submodule (`BH.MCP`),
  the game. Rule 2: the executor commits nothing.

## Files

SDK (`Assets/Plugins/BH.SDK/`):
- `Models/FileNames.cs` - modified: `AgentInstancesDirectory = "instances"` beside `AgentEndpointFile`.
- `Agent/AgentEndpoint.cs` - modified: `InstancesDirectoryFor`, `InstancePath`, `ListInstances`.
- `Tests/Agent/AgentEndpointTests.cs` - modified: tests for the three.

Game:
- `Assets/Code/Services/Shared/Agent/AgentBridgeService.cs` - modified: writes and deletes the
  instance file.

Server (`BH.MCP/`):
- `BridgeClient.cs` - modified: a selected pid, resolved to a file on every connect.
- `Tools/SessionTools.cs` - modified: `instance_list`, `instance_select`.
- `ServerInstructions.cs` - modified: one line.
- `README.md` - modified: the tool table.
- `Tests/BridgeClientTests.cs` - modified: selection tests.
- `Tests/ToolTests.cs` - modified only if it enumerates tool names and fails on the two new ones.

Docs:
- `Docs/Architecture/LEVEL_MCP.md` - modified: "Transport" bullets.
- `DocsPublic/{en,ru,zh}/docs/2_editor/5_workflow/7_ai-assistant.md` - modified; zh-Hant regenerated.

## Steps

### Phase 1 - SDK

1. `FileNames.cs`: under `AgentEndpointFile`, add
   `public const string AgentInstancesDirectory = "instances";` with a summary
   "Under AgentDirectory: one endpoint file per running game, named by its pid."
2. `AgentEndpoint.cs`, add:
   - `public static string InstancesDirectoryFor(string endpointPath)` - the `instances` folder beside
     the endpoint file: `Path.Combine(Path.GetDirectoryName(Path.GetFullPath(endpointPath)),
     FileNames.AgentInstancesDirectory)`. Derived from the endpoint path, not from the data path, so a
     server started with `--endpoint` finds the instances of exactly that data folder.
   - `public static string InstancePath(string endpointPath, int pid)` -
     `Path.Combine(InstancesDirectoryFor(endpointPath), pid + ".json")`.
   - `public static IReadOnlyList<AgentEndpoint> ListInstances(string endpointPath)` - every
     `*.json` in that folder that `TryRead` accepts AND whose name is `<Pid>.json` of its own `Pid`,
     ordered by pid. A missing folder is an empty list. No liveness check here: whether a pid is alive
     is the server's question (step 9), and a crashed game's file stays until it is read.
3. `AgentEndpointTests.cs`, three tests in a temp folder, `[Author(Metadata.Author.Vertoker)]` and
   two `[Category]`s like the file's existing tests:
   - `InstancePath_IsBesideTheEndpointFile` - `InstancePath("<tmp>/mcp/endpoint.json", 42)` is
     `<tmp>/mcp/instances/42.json`.
   - `ListInstances_ReadsValidFilesOnly` - write two valid instances (pids 7 and 3), one corrupt file
     and one valid file named `9.json` holding pid 8; expect pids `[3, 7]`.
   - `ListInstances_NoFolder_IsEmpty`.
4. Verify headless:
   `dotnet test Assets/Plugins/BH.SDK/Tests/BH.SDK.Tests.csproj --filter "TestCategory!=5_extreme"` -
   all green, the three new ones among them.

### Phase 2 - the game

5. `AgentBridgeService.StartListening`: after `endpoint.Write(path)`, also
   `endpoint.Write(AgentEndpoint.InstancePath(path, endpoint.Pid))`. Keep the instance path in `Run`
   (new readonly field `InstancePath`, set in the constructor beside `EndpointPath`).
6. `AgentBridgeService.StopListening`: after the existing endpoint block, delete `run.InstancePath`
   unconditionally (it is this process's own file) inside the same `try`, with `AgentEndpoint.Delete`.
7. Verify: Pinpoint assemblies of `Services.Shared.Tests` (`Docs/TESTING.md`); 0 failures beyond
   ones present before the change. By hand: start the editor with MCP on - `mcp/instances/<pid>.json`
   appears beside `endpoint.json`, identical content; switch MCP off - both vanish.

### Phase 3 - the server

8. `BridgeClient`:
   - New field `private int? _selectedPid;` and `public int? SelectedPid => _selectedPid;`.
   - New `public async Task SelectAsync(int? pid)`: under `_gate`, set `_selectedPid = pid` and
     `Close()`, so the next call connects to the new target.
   - New `public string TargetPath => _selectedPid is { } pid ? AgentEndpoint.InstancePath(
     _endpointPath, pid) : _endpointPath;`.
   - `ConnectAsync` reads `TargetPath` instead of `_endpointPath`. When a selected instance's file is
     missing, `NotConnected` says: "the selected game (pid N) is gone; instance_list shows the running
     ones, instance_select with no pid goes back to the default".
   - `EndpointPath` stays the default file (`GameLauncher` uses it).
9. `SessionTools`, two tools:
   - `instance_list` (read-only): `AgentEndpoint.ListInstances(_bridge.EndpointPath)`, drops entries
     whose pid is not a live process (`GameLauncher.RunningPid`-style check via
     `Process.GetProcessById` + `HasExited`), and returns per instance `pid`, `port`, `gv`,
     `isDefault` (its token equals the one in `endpoint.json`) and `isSelected`. Text result built
     like other server-only tools in `AppTools.cs` (find the helper they use for a plain result and
     reuse it). Description: "Every running Bullet Hero game with MCP on. With one game you never need
     this; with several, instance_select picks which one every later call goes to."
   - `instance_select(pid?)`: a pid not in the live list answers `BridgeTool.Error(
     AgentErrorCode.InvalidParams, ...)` naming the live pids; otherwise `SelectAsync(pid)` and
     answer with the new target. No pid = back to the default (`endpoint.json`, the last game started).
10. `ServerInstructions.cs`: append to item 9 one line "Several games running? instance_list, then
    instance_select." Keep `Text.Length <= ServerInstructions.MaxLength` (a test checks it).
11. `README.md`: the `SessionTools` row lists `session_status`, `instance_list`, `instance_select`.
12. `BridgeClientTests.cs`, using `FakeBridge` (it writes an endpoint file in a directory): two fakes
    in one temp `mcp` folder, the second also copied to `instances/<fake pid>.json`;
    `SelectAsync(secondPid)` then a call reaches the second fake (`Requests` non-empty there, empty on
    the first); `SelectAsync(null)` goes back. One test for the gone-instance message. Attributes as
    in the file.
13. Verify: `dotnet test BH.MCP/Tests/BH.MCP.Tests.csproj` all green.

### Phase 4 - docs

14. `LEVEL_MCP.md`, "Transport", the token bullet: replace "the last instance to start wins, and the
    pid says which one the server reached" with: every game also writes `instances/<pid>.json`
    (deleted on stop, its own file always); `endpoint.json` is the default target and the last game to
    start wins it; `instance_select` points one server at another pid. Add: several games need port 0.
15. `7_ai-assistant.md`, en/ru/zh, section "Connecting a client", after "Only this computer can
    connect, and only one client at a time": one paragraph - several games may run at once; the AI
    works in the last one started unless you ask it to switch, and it can list them; each game still
    takes one client. Then `python Helpers/Localization/zh_hant.py`. Page `date:` to the execution day.

## Verification

- SDK: step 4's command - all pass, three new.
- Server: `dotnet test BH.MCP/Tests/BH.MCP.Tests.csproj` - all pass, new selection tests included.
- Game: Pinpoint assemblies `Services.Shared.Tests` - no new failures.
- By hand: build `WIN_FREE` with MCP; start two copies with MCP on (port 0). From a client:
  `instance_list` shows both, the second `isDefault`; `instance_select` the first, `session_status`
  answers with the first one's screen (navigate it somewhere distinct to tell them apart); close the
  selected game - the next call says it is gone; `instance_select` with no pid - calls reach the other.

## Out of scope

- A shared or HTTP server, and several clients in one game (both rejected above).
- `app_launch` starting a second game while one runs: it still refuses (`GameLauncher.RunningPid` /
  `RunningGamePid`).
- A fixed port shared by several games (stays an error on the second).
- Choosing the instance in the game's UI, or showing other instances in the settings status line.

## Execution notes (2026-10-12)

- Executed as written, plus two small additions: `GameLauncher.IsAlive(pid)` (the liveness check
  step 9 asked for, now shared with `RunningPid`), and `app_launch` resetting the selection to the
  default before it starts a game, so a server pointed at a closed game reaches the new one.
- `ToolTests.ServerOnlyTools` lists the two new tools. The decision against a shared server went to
  `LEVEL_MCP.md` beside the reason the server is a separate process.
- Results: SDK `dotnet test` 2106/2106; `BH.MCP.Tests` 104/104; Unity `Services.Shared.Tests` +
  `BH.SDK.Tests` (categories 1-4) 3141/3141. The two-games check by hand is the author's.
