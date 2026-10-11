# MCP app control: navigate with launch arguments, launch the game

## Goal

An AI connected to Bullet Hero MCP can (1) move a running game to any screen the command line can
open - menu, editor, a level, a run, settings - by sending the same argument line, and (2) start the
game process itself when it is not running, with that line as its command line.

## Context

- Today the MCP surface is the level editor only. `session_status` answers on every screen
  (`Services/Root/Services/RootAgentHandlers.cs`), but the AI cannot leave the screen it finds:
  `LEVEL_MCP_PLAN_COMPLETED.md`, "Out of scope", excluded "Opening the editor screen from the menu on
  the AI's behalf", and `DocsPublic/en/docs/2_editor/5_workflow/7_ai-assistant.md` says "The AI cannot
  open the editor screen itself". This plan reverses that exclusion, on the author's request
  (2026-10-11).
- **The argument line is the interface.** The launch arguments already describe every reachable
  screen, are public (`DocsPublic/en/docs/1_game/12_launch-arguments.md`), parsed by
  `Services/Shared/Launch/LaunchArgsParser.cs` and consumed through `Services/Root/Services/
  LaunchArgsService.cs` (each request spent once by the screen that resolves it). Navigation re-arms
  those same requests and swaps the screen through `ScopeManager.Load`, so a navigation is exactly
  what a fresh launch with that line does, minus the process restart. No second navigation path.
- **The author decided (2026-10-11):**
  - `--game` from the AI is allowed and is an ordinary run: it records statistics like any other
    (`LaunchSource.Menu`, as `Docs/LAUNCH-ARGUMENTS.md` already says of a command-line run). The tool
    descriptions and the server instructions say the AI starts a run **only when the player asks**.
  - Launching the process is in scope, as its own phase.
- **What it must not break:**
  - The process-wide switches (`--autosave`, `--suppress-game-saves`, `--frame-stats`) answer the
    process and are read once (`Docs/LAUNCH-ARGUMENTS.md`, "Exemptions"). They stay launch-only:
    navigation refuses them; `app_launch` passes them through.
  - The author has priority: no navigation away from unsaved work, from a drag or scrub, from a save
    in progress, or from a run the player is playing.
  - `LaunchArgsService.Args` stays the process line - `AutosaveService`, `SettingsView`,
    `RootEntryPoint` and `RootChildLifetimeScope` read its switches and must keep seeing the launch.
- **Protocol version:** `AgentProtocol.Version` is NOT raised (additive method, and the author's rule
  is no raise before the first release, pv 1.3.0 - `BH.MCP/README.md`, "Versions and releases").
  `BH.MCP.csproj` `<Version>` stays as it is. No changelog entries (written at release time).
- Three repositories: the SDK submodule (`Assets/Plugins/BH.SDK`), the server submodule (`BH.MCP`),
  the game. Rule 2: nothing is committed by the executor.

## Files

SDK (`Assets/Plugins/BH.SDK/`):
- `Agent/AgentProtocol.cs` - modified: `Methods.AppNavigate = "app.navigate"`.
- `Agent/Messages/AppMessages.cs` - created: `AppNavigateRequest`, `AppNavigateResult`.
- `Agent/AgentLaunchLine.cs` - created (Phase 2): `Split(string line)`, moved from
  `LaunchArgsParser.Split`.
- `Tests/Agent/AgentProtocolTests.cs` - modified only if a test enumerates methods and needs it
  (it enumerates by reflection, so it should pass unchanged).
- `Tests/Agent/AgentLaunchLineTests.cs` - created (Phase 2).

Game:
- `Assets/Code/Services/Root/Services/LaunchArgsService.cs` - modified: `Request(LaunchArgs)`.
- `Assets/Code/Services/Root/Services/ScopeManager.cs` - modified: `public bool IsSwapping`.
- `Assets/Code/Services/Root/Services/AppNavigationService.cs` - created.
- `Assets/Code/Services/Root/Services/RootAgentHandlers.cs` - modified: registers `app.navigate`.
- `Assets/Code/Services/Root/RootScope.cs` - modified: registers `AppNavigationService`.
- `Assets/Code/Services/GameEditor/Agent/EditorAgentHandlers.cs` - modified: adds the editor's leave
  guard.
- `Assets/Code/Services/Game/Agent/GameAgentGuard.cs` - created; `Assets/Code/Services/Game/
  GameScope.cs` - modified: registers it.
- `Assets/Code/Services/Shared/Launch/LaunchArgsParser.cs` - modified (Phase 2): `Split` delegates to
  `AgentLaunchLine.Split`.
- `Assets/Code/Services/Root/Tests/LaunchArgsServiceTests.cs` - modified;
  `Assets/Code/Services/Root/Tests/AppNavigationServiceTests.cs` - created.

Server (`BH.MCP/`):
- `Tools/AppTools.cs` - created: `app_navigate`, `app_launch`.
- `GameLauncher.cs` - created (Phase 2): locate, refuse when running, start detached, wait.
- `BridgeClient.cs` - modified: `EndpointPath`, `Disconnect()`.
- `Program.cs` - modified: `WithTools<AppTools>(toolJson)`, `--game-exe` argument.
- `ToolJsonContext.cs` - modified only if a new parameter type needs it (both tools take `string`).
- `ServerInstructions.cs` - modified: one rule.
- `Tools/SessionTools.cs` - modified: `session_status` description names `app_launch`.
- `Tests/ToolTests.cs` - modified: a row for `app_navigate`; `Tests/GameLauncherTests.cs` - created.
- `README.md` - modified: tools table, "Connect a client" (`--game-exe`).

Docs:
- `Docs/Architecture/LEVEL_MCP.md` - new section "Navigation and launch".
- `Docs/LAUNCH-ARGUMENTS.md` - the runtime path (one paragraph under "Rules that are about the code").
- `DocsPublic/<lang>/docs/2_editor/5_workflow/7_ai-assistant.md`, every language folder that has it - the AI can open screens and
  start the game; only at the player's request for a run.
- `DocsPublic/<lang>/docs/1_game/12_launch-arguments.md` - one line: an MCP assistant can send
  the same arguments to a running game (each language folder that has the page).

## Phase 1 - navigation inside a running game

### Step 1. SDK: the method and its messages

- `AgentProtocol.Methods.AppNavigate = "app.navigate"`, with a `/// <summary>` like its neighbours.
- `AppMessages.cs`, same style as `SessionMessages.cs` (Newtonsoft `[JsonProperty]`, camelCase):
  - `AppNavigateRequest { [JsonProperty("args")] string Args }` - one line, the command-line syntax.
  - `AppNavigateResult { [JsonProperty("screen")] string Screen; [JsonProperty("warnings")]
    List<string> Warnings }` - the screen key lower-cased as `session.status` gives it; warnings are
    the parser's diagnostics, empty list when none.

Verify: `dotnet test Assets/Plugins/BH.SDK/BH.SDK.csproj` (or the SDK tests project it builds) -
all green, `AgentProtocolTests.MethodNames_AreUnique_AndAreaDotVerb` included.

### Step 2. `LaunchArgsService.Request` and `ScopeManager.IsSwapping`

- `ScopeManager`: `/// <summary> Whether a swap is in flight; Load drops a second one. </summary>
  public bool IsSwapping => _swapping;`
- `LaunchArgsService`:
  - a private `LaunchArgs _request`, set to `Args` in the constructor;
  - `PlayerInfo` reads `_request.ToPlayerInfo(LaunchSource.Menu)` and `TryTakeSettings` reads
    `_request.Tab` (both read `Args` today);
  - `public void Request(LaunchArgs request)` - replaces EVERY pending request (level target,
    auto-play, settings) from `request`, exactly as the constructor sets them from `Args`, and sets
    `_request = request`. A request left unspent by the previous call is dropped, not merged.
  - `BootScopeKey` stays the process line's; add `public static string ScopeKeyOf(LaunchArgs args)`
    returning `EditorScopeKey` for `LaunchScreen.Editor` and null otherwise, and make `BootScopeKey`
    call it.
- `LaunchArgsServiceTests`: `Request` replaces an unspent level target; `Request` with `--game
  --level X --lives 1` makes `TryTakeAutoPlay` true once and `PlayerInfo` carry one life; `Args`
  still holds the process line after a `Request`.

Verify: Pinpoint (`Docs/TESTING.md`) on `LaunchArgsServiceTests` - all green.

### Step 3. `AppNavigationService` (Services.Root)

A singleton registered in `RootScope` beside `RootAgentHandlers`.

- `public IDisposable AddLeaveGuard(Action guard)` - a scope adds a guard on start and disposes it
  on end; a guard throws `AgentException` to refuse. Guards run in the order added.
- `public async UniTask<AppNavigateResult> Navigate(string line, CancellationToken token)`:
  1. `var args = LaunchArgsParser.Parse(LaunchArgsParser.Split(line ?? string.Empty));`
  2. If `args.Autosave.HasValue || args.SuppressGameSaves || args.FrameStats`: throw
     `AgentException(AgentErrorCode.InvalidParams, "--autosave, --suppress-game-saves and
     --frame-stats apply to a whole launch; pass them to app_launch instead.")`.
  3. If `_scopes.IsSwapping` or `_busy.IsBusy` (`BusyGateService`): throw `AgentErrorCode.Busy`,
     "The game is switching screens or saving; retry in a moment."
  4. Run every leave guard.
  5. `_launchArgs.Request(args)`; `var key = LaunchArgsService.ScopeKeyOf(args) ?? _scopes.BootKey;`
     `_scopes.Load(key);`
  6. `await UniTask.WaitUntil(() => !_scopes.IsSwapping, cancellationToken: token);` - Load starts
     the swap synchronously, so the flag is already set here.
  7. If `_scopes.ActiveKey != key`: throw `AgentErrorCode.Refused`, "The author cancelled the screen
     load." Else return `Screen = key.ToLowerInvariant()`, `Warnings = args.Diagnostics.ToList()`.
- The same screen is reloaded when it is already up (`--menu` on the menu rebuilds the menu). That
  is the launch semantics and is documented, not special-cased.
- **Nothing after step 5 may touch a scope's object**: the outgoing screen is torn down during the
  await. Only `ScopeManager` and locals.
- `RootAgentHandlers.Start` registers `AgentProtocol.Methods.AppNavigate`: read
  `AgentRequest.Read<AppNavigateRequest>(parameters)`, call `Navigate(request.Args, token)`, return
  `JObject.FromObject(result)`. Keep the registration for the app's lifetime (it is not overridden by
  any scope).
- `AppNavigationServiceTests` (Services.Root.Tests): construct the service over test doubles the
  existing Root tests already use for `ScopeManager`/`BusyGateService` where they exist; if
  `ScopeManager` cannot be constructed in an EditMode test, test only steps 1-4 by extracting them
  into `internal static void Check(LaunchArgs args, bool swapping, bool busy, IEnumerable<Action>
  guards)` and testing that: each process switch refused with `invalid_params`; swapping or busy
  refused with `busy`; a throwing guard's code passes through; a clean line passes.

Verify: Pinpoint on the two Root test classes - all green; Unity console has no compile errors
(`Library/Bee/tundra.log.json` if the total is 0).

### Step 4. The leave guards

- **Editor** (`EditorAgentHandlers.Start`, kept with the other registrations and disposed with
  them): a guard that throws
  - `AgentErrorCode.UserBusy` when `UserActivityMonitor.IsWriteBlocked`, "The author is dragging or
    scrubbing; retry in a moment.";
  - `AgentErrorCode.UnsavedChanges` when `LevelDirtyService.IsDirty`, "The open level has unsaved
    changes: save it with level_save, or ask the author.".
- **Game** (`Services/Game/Agent/GameAgentGuard.cs`, `IStartable, IDisposable`, registered in
  `GameScope` with `.AsImplementedInterfaces()`): throws `AgentErrorCode.UserBusy`, "The player is in
  a run; pause it or wait for the result.", when `PlayData.playInframe` is true and
  `GameData.PlayerInfo.Bot == BotKind.None` (a bot run may be left at any time; `GameEntryPoint`
  line ~138 reads the bot the same way). `PlayData` is the root's `[SerializeField]` instance
  (`RootScope`), resolved by injection.
- Menu and Sandbox add no guard.

Verify: compiles (Unity console clean); Broad is not needed yet.

### Step 5. Server: `app_navigate`

- `Tools/AppTools.cs`, `[McpServerToolType]`, non-static, constructor `(BridgeClient bridge)`:
  - `[McpServerTool(Name = "app_navigate")]`, parameter `string args`, forwards
    `AgentProtocol.Methods.AppNavigate` with `new { args }` through `BridgeTool.ForwardAsync`.
  - Description (the AI reads it; keep it close to this):
    "Move the running game to another screen with a line of its launch arguments, exactly as if it
    were started with them: '--editor', '--editor --level <id or folder>', '--level <id>' (the level's
    page in the menu), '--settings [tab]', '--menu', '--level <id> --game [--speed --lives --seed
    --bot --checkpoints --no-checkpoints --no-collision]'. --game starts a real run that counts in the
    player's statistics: use it only when the player asked for a run. --autosave,
    --suppress-game-saves and --frame-stats apply to a whole launch and are refused here (see
    app_launch). Refused with unsaved_changes while the editor's level is unsaved, user_busy while the
    author drags or the player is in a run. Returns the screen and the parser's warnings; then call
    session_status."
- `Program.cs`: `WithTools<AppTools>(toolJson)` beside the others.
- `ServerInstructions.cs`: add rule 9 and keep the text within `MaxLength`:
  "9. app_navigate and app_launch take the game's launch arguments. Start a run (--game) only when
  the player asks; it counts in their statistics."
  Change the first line from "You are editing a Bullet Hero level in the running game's level
  editor" to "You work in the Bullet Hero game, mostly in its level editor,".
- `ToolTests`: a row `Row("app_navigate", AgentProtocol.Methods.AppNavigate, "{\"args\":\"--editor\"}",
  t => t.App.AppNavigate("--editor"))` - follow the existing rows' shape exactly, including how the
  fixture exposes tool instances (add `App` the way `Level`, `History` etc. are exposed).

Verify: `cd BH.MCP && dotnet test Tests/BH.MCP.Tests.csproj` - all green; the
`ServerInstructions` length test passes.

### Step 6. Phase 1 docs

- `Docs/Architecture/LEVEL_MCP.md`, new section "Navigation and launch": the line is the interface;
  `LaunchArgsService.Request` re-arms what the constructor arms; `ScopeManager.Load` swaps; leave
  guards (editor, game) and who adds them; process switches refused; same screen is reloaded; this
  supersedes the exclusion in `LEVEL_MCP_PLAN_COMPLETED.md`.
- `Docs/LAUNCH-ARGUMENTS.md`, under "Rules that are about the code": "A running game takes the same
  line from MCP (`app.navigate`): `LaunchArgsService.Request` replaces the pending requests and the
  screen is swapped, so a navigation is a launch without the restart. `Args` stays the process line."
- `BH.MCP/README.md` tools table: an `AppTools` row (`app_navigate` | move the running game with a
  launch-argument line; `app_launch` | start the game when it is not running).
- DocsPublic `7_ai-assistant.md`, every language: replace "The AI cannot open the editor screen
  itself" (step 5 of "Connecting a client") with: the AI can open the editor, a level or settings by
  itself, and start a run only when you ask; add to "What the AI can do": "move the game to another
  screen, the same way launch arguments do - [[12_launch-arguments]]". Follow `DocsPublic/CLAUDE.md`
  for links and values.
- DocsPublic `12_launch-arguments.md`, every language that has it: one line after the intro, "An AI
  assistant connected over MCP can send the same arguments to a game that is already running -
  [[7_ai-assistant]]."

Verify: grep every DocsPublic language folder for "cannot open the editor" (and its ru/zh wording) -
no hits.

### Step 7. Phase 1 live check (needs the author's permission for Play mode)

1. Publish: `cd BH.MCP && dotnet publish BH.MCP.csproj -c Release -r win-x64 -o bin/publish/win-x64`.
2. Unity Play mode, MCP enabled, menu up. Over the server (scratchpad script speaking stdio JSON-RPC,
   as the earlier handshake checks did): `app_navigate "--editor"` -> `screen: editor`;
   `session_status` -> screen editor.
3. `app_navigate "--menu --editor"` -> menu with a warning in `warnings`.
4. Open a level, change something without saving, `app_navigate "--menu"` -> `unsaved_changes`.
5. `app_navigate "--autosave off"` -> `invalid_params`.

## Phase 2 - launching the game process

### Step 8. SDK: `AgentLaunchLine.Split`

- Move the body of `LaunchArgsParser.Split` into `BH.SDK.Agent.AgentLaunchLine.Split(string line)`
  (pure string code, no UnityEngine - check before moving). `LaunchArgsParser.Split` becomes a
  one-line call to it, so `LaunchArgsEditorResolver`, `AndroidLaunchArgsInstaller` and the existing
  `LaunchArgsParserTests` stay unchanged.
- `AgentLaunchLineTests` (SDK): the three cases `LaunchArgsParserTests` has for `Split` (quoted path
  with spaces, empty/whitespace, tabs).

Verify: SDK tests green; Pinpoint on `LaunchArgsParserTests` green.

### Step 9. Server: `GameLauncher`

`BH.MCP/GameLauncher.cs`, a sealed class registered as a singleton in `Program.cs`, constructed with
the `BridgeClient` and the optional `--game-exe` value (parsed like `--endpoint` in `Program.cs`).

- **Locate** (`internal static string Locate(string baseDirectory, string ownPath, string
  overridePath, OSPlatform os)`, unit-tested):
  - `overridePath` set: return it if the file or directory exists, else null.
  - Windows: in `baseDirectory`, the `*.exe` files other than `ownPath` and `UnityCrashHandler*.exe`
    that have a sibling directory `<stem>_Data`. Exactly one -> it; otherwise null.
  - Linux: files whose stem (name without a trailing `.x86_64`) has a sibling `<stem>_Data`, other
    than `ownPath`. Exactly one -> it; otherwise null.
  - macOS: walk up from `baseDirectory` to the first ancestor whose name ends in `.app`; return that
    bundle directory, or null. (The server sits at `<Game>.app/Contents/Resources/mcp/<rid>/`,
    `AgentServerFiles.RelativeDirectory`.)
- **Running?** `AgentEndpoint.TryRead(bridge.EndpointPath, ...)` succeeds and
  `Process.GetProcessById(endpoint.Pid)` exists and has not exited -> running. Any exception from
  `GetProcessById` -> not running (a stale file).
- **Start** (`ProcessStartInfo`, never inheriting the server's stdio, which is the MCP transport):
  - Windows: `UseShellExecute = true`, `FileName = exe`, `Arguments = line` (verbatim, the way a
    shortcut passes it).
  - Linux: `FileName = "/bin/sh"`, `UseShellExecute = false`, `ArgumentList`: `-c`,
    `if command -v setsid >/dev/null 2>&1; then setsid "$0" "$@" </dev/null >/dev/null 2>&1 & else
    "$0" "$@" </dev/null >/dev/null 2>&1 & fi`, the executable, then each token of
    `AgentLaunchLine.Split(line)`.
  - macOS: `FileName = "open"`, `UseShellExecute = false`, `ArgumentList`: `-n`, the bundle, `--args`,
    then each token.
- **Wait**: note `DateTime.UtcNow` before starting; poll every 500 ms up to
  `EndpointWaitSeconds = 90` (a const on `GameLauncher`) for an endpoint file whose
  `File.GetLastWriteTimeUtc` is at or after that moment minus 1 s and which `TryRead` accepts. Then
  `bridge.Disconnect()` so the next call connects to the new game.
- `BridgeClient`: `public string EndpointPath => _endpointPath;` and `public void Disconnect()` that
  takes `_gate`, disposes the current connection and nulls it (the same fields `CallAsync`'s
  reconnect path resets).

### Step 10. Server: `app_launch`

In `AppTools` (constructor gains `GameLauncher`):

- `[McpServerTool(Name = "app_launch")]`, parameter `string args = ""`.
- Results, all through the same JSON shape `BridgeTool` uses (an error result with `code` and
  `message`; make `BridgeTool.Refusal` reachable or add a small `BridgeTool.Error(code, message)`):
  - running -> error `refused`: "Bullet Hero is already running (pid N); use app_navigate.";
  - not located -> error `not_found`: "No game executable beside the server. A development server
    (BH.MCP/bin) has no game next to it: start the game or Unity Play mode by hand, or set
    --game-exe <path> in the client config.";
  - the start throws -> error `internal` with the exception message;
  - no endpoint within the wait -> error `not_connected`: "The game was started but opened no MCP
    bridge within 90 s: MCP may be off in Settings -> Game editor -> MCP, or it is still loading.
    Call session_status in a moment.";
  - success -> text `{"started":true,"screen":"<from a session.status call>"}`.
- Description: "Start Bullet Hero when it is not running, with a line of its launch arguments (the
  same syntax as app_navigate, plus --autosave on|off, --suppress-game-saves, --frame-stats). Only at
  the player's request. Works only for an installed game next to this server, and only if MCP is
  enabled in the game's settings. Waits for the game's bridge, up to 90 s."
- `SessionTools.SessionStatus` description: replace "ask the author to open the game and enable MCP
  in Settings" with "start it with app_launch if the player wants, or ask the author to open the game
  and enable MCP in Settings".
- `README.md` "Connect a client": `--game-exe <path>` is optional; without it the server looks for
  the game beside itself.
- `GameLauncherTests`: `Locate` over temp directories for the three layouts (one match, none, two
  candidates -> null, own exe excluded, crash handler excluded); the running check with an endpoint
  file naming the test's own pid (running) and pid 0 or a dead pid (not running).

Verify: `dotnet test Tests/BH.MCP.Tests.csproj` green.

### Step 11. Phase 2 live check (needs the author's permission for a build)

1. Windows player build (any `WIN_*` profile), with MCP already enabled in its settings (the build
   shares `persistentDataPath` with the Editor, so the Editor's setting carries over).
2. Game not running. From a scratchpad script, start the BUILT server
   (`<build>/Bullet Hero MCP.exe`) and call `app_launch "--editor"` -> the game starts, the result
   names screen `editor` within 90 s.
3. Call `app_launch ""` again -> `refused`, pid named.
4. Kill the server process (as a client does on exit) -> the game keeps running. **If the game dies
   with the server, stop and report**: the client's job object kills children, and the start needs
   a breakaway flag this plan does not specify.
5. Close the game, set MCP off in its settings, `app_launch` -> `not_connected` after 90 s; set it
   back on.
6. Linux and macOS starts are not verified here; say so in the report.

### Step 12. Close

- Pinpoint assemblies (`Docs/TESTING.md`) for Services.Root.Tests, Services.Shared.Tests,
  Services.Game.Tests and Services.GameEditor.Tests; SDK and BH.MCP test runs. Report the numbers.
- Rename this file to `MCP_APP_CONTROL_PLAN_COMPLETED.md` with `git mv`.

## Verification (summary)

- SDK: `dotnet test` green.
- BH.MCP: `dotnet test Tests/BH.MCP.Tests.csproj` green; publish succeeds.
- Unity: the Pinpoint assemblies above green, console clean.
- Live: steps 7 and 11.

## Out of scope

- Starting the Unity Editor or entering Play mode from the server (the author does that; Unity MCP is
  a different server).
- Launching through Steam (`steam://run`): the executable is started directly. Steam overlay and
  playtime may not attach; `SteamRuntime` initialises with the app id either way.
- Quitting or restarting the game from the AI.
- Any new launch argument, or changing what an existing one means.
- Statistics exemptions for AI-started runs (the author chose ordinary runs).
- Mobile: navigation works wherever MCP works, which is desktop only; launching is desktop only.
- Raising `AgentProtocol.Version` or the server's `<Version>`.

## Outcome (2026-10-12)

Executed and verified. Numbers: BH.MCP tests 84/84; SDK `BH.SDK.Tests.Agent` 340/340 headless; Unity
EditMode Services.Root/Shared/GameEditor + BH.SDK 4613/4613 (minus `5_extreme`), Shared.Tests 949/949.

Deviations, absorbed and recorded:
- Step 4: the editor guard is its own class, `Services/GameEditor/Agent/EditorLeaveGuard.cs` (registered
  in `EditorScope`), not code inside `EditorAgentHandlers` (a file with mixed line endings and enough in
  it). The game guard is `Services/Game/Services/GameLeaveGuard.cs` and reads `PlayData.playLevel`, not
  `playInframe`: `playInframe` stays true on a paused or finished run, `playLevel` is what
  `PlayerService.Pause`/`Stop` clear.
- Step 3: `RootAgentHandlers` reads its params inline; `AgentRequest` lives in Services.GameEditor,
  which Services.Root cannot reference.
- Step 10: the running check also looks for a live process of the located executable
  (`GameLauncher.RunningGamePid`). The live check found it: with MCP off the game writes no endpoint, and
  a second `app_launch` opened a second game.
- Found by the live check and fixed (not in the plan): `level_list` right after a navigation threw
  `ArgumentException` (two overlapping `LevelsExplorer.Fetch` calls registering one folder), and a
  `--level ... --game` navigation from the editor never started (the menu browser over a cache the
  editor had filled raised no `EntriesUpdated`). `Docs/Architecture/LEVEL_BROWSER.md` records both.

Live, Unity Play mode: `--editor`, `--editor --level <id>`, `--settings graphics`, a warning for two
screens, `invalid_params` for `--autosave`, `unsaved_changes` after an edit, `user_busy` in a player run,
leaving a bot run, `--game` from the editor. Live, a WIN_FREE_Debug player build: `app_launch "--editor"`
up in about 3 s on the editor screen; a second call `refused`; the game survives the server being
killed; MCP off gives `not_connected` after 90 s and a second call `refused` naming the pid. Not
verified: Linux and macOS starts, and a client that kills its servers through a job object.

## Open risks

- **Job objects on Windows** (step 11.4): a client that runs its servers in a kill-on-close job takes
  the game down with it. Detected by the live check, not designed around.
- **Linux/macOS start paths** are written from the documented behaviour of `setsid` and `open` and
  are untested here.
- **A level target that never matches** leaves the request pending, as on the command line; the next
  `Request` replaces it.
