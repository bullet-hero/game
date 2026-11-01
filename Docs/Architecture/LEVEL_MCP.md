# Level MCP - an AI co-author driving the live editor

Design facts behind the MCP bridge that the code cannot say by itself. What the author and a player
read (connecting a client, what the AI may do, the settings, the `ai/` folder) is the public page
`DocsPublic/en/docs/2_editor/5_workflow/7_ai-assistant.md`. The wire contract is the SDK's `Agent/`
(`AgentProtocol`, `AgentErrorCode`, `AgentRules`); the server is its own repository,
[bullet-hero/mcp](https://github.com/bullet-hero/mcp), checked out as the `BH.MCP` submodule, and its
README is `BH.MCP/README.md`; the music analysis is the SDK's `Docs/MUSIC.md`. The folder
files (`Assets/Code/Services/Shared/Agent/AGENTS.md`,
`Assets/Code/Services/GameEditor/Agent/AGENTS.md`, `Assets/Code/GameEditor/Agent/AGENTS.md`,
`Assets/Plugins/BH.SDK/Agent/AGENTS.md`) carry the per-type traps.

Any MCP client edits the level open in the RUNNING editor while the author watches. There is one
model (`Level`/`LevelMeta`/`LevelState`) and one `OperationGraph`: the AI reads the editor's state and
writes only through `LevelEditorOperation`s, so every change is live, undoable and subject to
`LevelEditor.IsLocked`. No second copy of the level exists anywhere, and nothing runs headless.

## Operational inspection and authoring review

A client can exercise the built `BH.MCP.exe --stdio` directly when an integrated MCP connection is
unavailable: send `initialize`, `notifications/initialized`, then newline-delimited JSON-RPC tool
or prompt calls. Use the built server beside the intended game, its configured endpoint and
`local.json` MCP setting; do not carry a developer machine's build path into shared configuration.
The one-client rule still applies, so a second diagnostic client cannot displace a live authoring
client. Publishing over a running server can terminate that connection.

For large `edit_batch` inputs, use `opsFile` and respect `AgentRules.MaxBatchOps`. Separate batches
are separate undo steps: if a later batch fails, earlier successful batches remain applied. Check
spans before sending them. After navigation, confirm the target and playback state before captures
or playhead operations; a playing authoring session can legitimately answer `user_busy`.

`BH.MCP/Prompts/WorkflowPrompts.cs` owns the reusable `recreate_picture` procedure. Reuse catalog
shapes first, keep custom polygons to meaningful corners, overlay shading on one base silhouette,
and let covered parts extend beneath their neighbors. A top-layer reference quad stays inactive
when hidden (`active: false`), rather than being left active at alpha zero. Compare the full camera
frame and close regions. Pack repeated units as prefabs; author templates at small local layers
and remember that a `create` request specifies the effective layer. Extend backgrounds to the
frame edges instead of leaving accidental margins around a portrait reference.

Author feedback from 2026-10-14 supplies review criteria for playable recreations, not model
validation rules. Telegraph a hazard with a harmless ghost before it becomes dangerous; keep large
attacks and exits readable instead of accelerating a collider into the player. Judge character rigs
over consecutive half-beats, including hands on props, joints, draw order and light-relative shading.
For the reviewed character sections, the figures and props were hazards while backgrounds, shadows,
ghosts and particles stayed harmless. Preserve that distinction in the level's own brief.

Walking choreography can need a real camera pan. Camera-parented content and world-space floor marks
produce different motion; a separate pan-only parent lets a camera bob remain visible. Inspect
parent-relative layers rather than compensating with extreme parent layers, and remember that
shrinking the avatar also changes its movement. Review walls at the supported ultrawide limit so a
supposed dash-through barrier cannot be bypassed off the side. A requested fade of figures means
their alpha reaches zero, not a dark overlay covering an otherwise unchanged scene.

## Where each layer lives

```
MCP client --stdio--> Bullet Hero MCP (net8, BH.MCP submodule)
                        | reads <persistentDataPath>/mcp/endpoint.json (port, token, pid)
                        | TCP on loopback, one JSON-RPC 2.0 object per line
                        v
game: Services.Shared/Agent       AgentBridgeService, AgentHandlerRegistry, AgentLocalSettings
      Services.Root               the root session.status; ViewsUnmanaged/McpSettingsView
      Services.GameEditor/Agent   every editor handler, registered while EditorScope lives
      GameEditor/Agent            OpAgentBatch and the IAgentStep contract
      BH.SDK/Agent (pure)         protocol constants and DTOs, AgentValueCodec, TimeAddress,
                                  MusicGrid, imaging, AgentGuideManifest
      BH.SDK/Services/AudioAnalysis (pure)  the music analysis
      Services.Editor             Agent/GuideBuildStep (the guide), Build/AgentServerBuildStep
```

The server is a separate process because MCP clients launch servers over stdio and the official C# SDK
(`ModelContextProtocol`) targets modern .NET, which an IL2CPP player cannot load. It is thin: it
connects, forwards a tool call to the bridge and formats the answer. Editor logic lives in the game;
pure logic lives in the SDK, so the game, the server and `dotnet test` share one copy. The bridge
compiles on every platform and never starts on mobile (`Application.isMobilePlatform`).

Every client spawns its own server and the server dies with it (stdin closes). One shared server for
every client and every game, as Unity MCP runs, was rejected: it has to exist before a client connects,
so with the game down `app_launch` has nothing to run in; a localhost HTTP listener reopens what raw
TCP closes (below); and two AIs in one level break the badge, Stop and one batch per undo step.
Several games are reached from files instead ("Several games", below).

## Transport: raw TCP on loopback, a token, one client

- **Raw TCP, not HTTP or WebSocket.** A browser cannot open a raw TCP connection, which removes the
  DNS-rebinding class of attack a localhost HTTP server has. The listener binds `AgentProtocol.Host`
  only; the port comes from `local.json` (`AgentLocalSettings.Port`, zero means ephemeral).
- **The token.** The bridge writes `FileNames.AgentEndpointFile` under `FileNames.AgentDirectory` in
  the user's `persistentDataPath` (`AgentEndpoint`): port, a fresh random token
  (`AgentProtocol.TokenLength`), pid, gv. The first request must be `hello` with that token; a wrong
  token is `bad_token`, a different `AgentProtocol.Version` is `protocol_mismatch`, both close the
  socket. The file is deleted on stop only while it still carries this run's token, so a second game
  instance that took it over keeps it.
- **Several games.** Every game also writes its own `instances/<pid>.json`
  (`FileNames.AgentInstancesDirectory`, beside the endpoint file; `AgentEndpoint.InstancePath`) and
  always deletes it on stop. `endpoint.json` stays the default target and the last game to start wins
  it, so a client config never changes. The server's `instance_list` reads the folder
  (`AgentEndpoint.ListInstances`) and drops a pid that is not alive (a crashed game's file stays);
  `instance_select` points that one server process at another pid (`BridgeClient.SelectAsync`), and
  `app_launch` resets it to the default. Each game still takes one client. A fixed port shared by two
  games fails on the second (its status line shows it): several games need port `0`.
- **Framing.** UTF-8, one object per line, at most `AgentProtocol.MaxMessageBytes`
  (`AgentLineFramer`, byte-based, so a character split across reads is safe).
- **One client at a time.** A second connection is answered `busy` and closed. The badge's Stop drops
  the client, cancels its call and refuses every handshake `stopped` until the MCP setting is switched
  off (or the game restarts); not stored.
- **The badge** (`AgentBadgeView`, under the viewport's search row, folding with the viewport tools)
  exists only while a client is connected and not stopped, and for `AgentBadgeView.DisconnectHoldMs`
  after it leaves - a client that connects per step (a script per batch, a fresh server process each
  time) otherwise reads as an amber flash and nothing between steps. It shows the word `AI`,
  green idle, amber while a write or capture runs (`AgentPresence`), red while the client's last call
  ended `internal` (`AgentBridgeService.CallFailure`, published from `Tick`); the state in words is its
  tooltip, its one button the Stop cross.
- **A method the registry lacks is `no_editor` while no editor scope lives** (`SessionIdSource` is null
  then), with a pointer to `app_navigate "--editor"`; inside the editor it is `not_found`.
- **Both socket threads poll** (`Pending()`, `Socket.Poll`), because under IL2CPP a closed socket does
  not wake a blocked accept or read: a blocking accept makes switching MCP off wait out the accept
  thread's whole join on the main thread, a visible hitch.

## The main-thread queue

The socket lives on its own threads (an accept thread, one serve thread per client). A request is
validated and queued there; `AgentBridgeService.Tick` executes it on the main thread, strictly one at
a time, and the serve thread waits for the answer before it reads the next line. Nothing on a socket
thread touches Unity except `BHLogger`; `persistentDataPath` and `Application.version` are read once
when listening starts. A call that outlives `AgentRules.CallTimeoutSeconds` is cancelled through its
token and answered `internal`; the server has its own guard a little above that, because a stalled
player loop stalls `Tick` as well. Only pure SDK work leaves the main thread on purpose (the audio
analysis, on the thread pool).

Two things wrap every call in `Dispatch`, both so the author can follow what the AI does:

- **Pacing.** A call `AgentPacing.IsPaced` names (every write, history step, selection, level and
  prefab-mode change) waits until `AgentLocalSettings.OperationDelay` has passed since the previous
  such call ended, capped at `MaxOperationDelay`; 0 is no wait. The wait counts against the call's
  timeout and holds the queue, so the next request waits too. Reads are never paced (they change
  nothing on screen), and neither is the transport or the playhead (`playback.set`, `playhead.*`,
  captures, `music.play`): a pause or a seek that arrived late would land a capture on the wrong
  frame. A batch is one operation, so its ops still land together.
- **Silence.** `UiSoundSilence` is held from the call's start until the frame after it ends (what a
  call changed is drawn, and would sound, on that frame), so nothing the AI causes plays an
  interface sound: `INTERFACE_SOUND.md`.

## Every write is one `OpAgentBatch`

Handlers never write `Level`/`LevelMeta`/`LevelState` fields. The one write tool, `edit_batch`
(at most `AgentRules.MaxBatchOps` ops), becomes ONE `OpAgentBatch` executed through
`LevelEditor.Execute`, so one batch is one History row (`op_group_ai-batch` plus the AI's caption,
carried on `OperationNode.Caption` because a pooled operation is reset on eviction) and one Ctrl+Z.

- **Why not `OpGroup`/`GroupBuilder`.** A group `Init`s every child before the first one runs, and
  `CreateObjectOperation` mints its `ObjectId` inside its first `Redo`, so a later op in the same group
  cannot name an object created earlier in it. A batch holds `IAgentStep`s instead (pure data from
  `AgentBatchParser`); the first `Redo` walks them in order, resolves `$ref`s from ids earlier steps
  created, validates each against the level as the earlier steps left it, then rents, `Init`s and runs
  its child operations. It copies its own `TargetScope`/`TargetCounter` onto every child before that
  child's `Redo`, since the children do not exist when `Execute` pins the batch's scope.
- **Rollback.** On the first failure every child already run is undone in reverse, released together
  with whatever the failing step rented, `Children` is cleared (or the pool would release them twice)
  and the batch reports `WasRefused`; `LevelEditor.Execute` retracts the node and returns false, and
  the answer is `refused` naming the request's op index. A child that throws gets the same rollback
  and the call answers `internal`. A refused batch still consumes the object ids it minted.
- **Replay.** A later `Redo`/`Undo` (the author's Ctrl+Y/Ctrl+Z) replays `Children` like `OpGroup`;
  creates reuse their cached object and id, so the replay is exact.
- **The AI's vocabulary.** Times are global frames from `FrameRules.MinFrame` (or `"s:"` seconds, or
  musical addresses through `MusicGrid`), layers are effective, positions may be world units; the
  steps convert to what the file stores (keyframe frames local to the span, the local layer). Verb
  inputs are clamped with the SDK `Rules` constant that owns the range and reported as warnings.
- **Refs are one namespace.** A `$ref` names an object, an audio track, a `prefab_pack` template, a
  `shapedef` shape or a `theme`, each resolved by the step that takes that kind (`AgentStepContext`).
  `create ... polygon` is a `ShapeDefStep` under the internal ref `$a#shape` plus a size and a position
  key, so the outline draws where it was given; an outline the level already holds is reused, not
  added again. A shape is added through `OpLevelAddShapeResource`, which registers its mesh at once -
  the reason `shapedef` exists beside `raw.set`, whose shapes stay data until the level is reopened.
- **A template's root objects are the root's children.** `CreateObjectOperation` spans a new child over
  its parent, so in Prefab Mode a `create` with no duration would cover the whole template and drop its
  start; the parser adds a `SpanStep` (`TemplateOnly`, a no-op in the level) that keeps the start.
- **Two objects never share an effective layer while both play.** The parser appends `LaneStep` after
  the last op: every object the batch created, or whose layer, parent or span a step set
  (`AgentStepContext.LaneMoved`), that lands on a lane another object holds over an overlapping
  resolved span moves up to the first free one, its subtree with it, parents first, in the same undo
  step and with a warning. The editor's own create already searches a free lane
  (`LayerMath.FindFirstFreeLayer`), but an explicit `layer`, `parent` or `span` does not search, and
  equal lanes draw in id order, which nobody chose. A placement's copies are not in the scope, so a prefab's content may
  share lanes with the level - only the placement takes one. Existing content the batch did not touch
  is never moved.

A few writes are not batches: `resource.import` (the service executes its own operation),
`validate.fix` (`OpLevelFixRules`), `command.run` (a whitelisted editor command) and `raw.set`
(`OpLevelRawEdit` over the AI's own draft). Each is still one operation and one undo step.

## Revisions and the change log

`EditorAgentSession.Revision` moves on `OperationBuffer.BufferUpdated` (Execute, Undo, Redo, every
history-jump step and Clear) and on `EditorService.LevelOpened`, and on nothing else: also counting
`UndoApplied`/`AnyApplied` would count one step twice. `SessionId` is a fresh GUID per opened level.
Every result carries both plus `scope` (`level` or `prefab:<guid>`); every write takes
`expectedRevision`, and a mismatch is `stale` with the current revision, so the AI never writes over a
change it has not read. `AgentChangeLog` is a ring of `AgentRules.ChangeLogCapacity` entries
`{ revision, source, nameKey, caption }`: `source` is `ai` only for buffer updates raised inside
`BeginAiWrite()`, everything else is the author's; an undo names the node it left with the caption
`undo`. `changes_since` answers `truncated` when the ring or a level open dropped what was asked for.
`history.get` marks a node `ai` by the same rule (`EditorAgentSession.IsAiNode`: a batch, or any node a
forward step inside `BeginAiWrite()` made), so a raw edit, a rule fix, a command or an import the AI ran
reads as the AI's in both answers.

## The author has priority

`UserActivityMonitor.IsAuthorBusy` is the one answer to "may the AI act now": playback (the AI's own
`music_play` held out through `HoldPlayback`), a gizmo drag, a timeline scrub
(`PlayheadScrubTracker`, fed by all five timelines), a pointer down in the viewport, a focused text
field, read-only mode, or the busy slot taken. Only its narrower half `IsWriteBlocked` (a gizmo drag
or a scrub) refuses a write with `user_busy`; a capture or playback is refused `user_busy` while the
author is busy at all, and aborted `preempted` when `Interrupted` fires mid-way (a transition into busy,
or any author move of the playhead). After a preempt the playhead is never touched again. Writes that
are not level edits (`context.write`) take the busy slot themselves; a capture does not (it writes
nothing, and taking the slot would preempt itself and drop the author's Ctrl+S).

**Playback is the one exception the AI may undo.** `PlayerService.InitLevel` restarts every level it
builds, so the editor plays a level the moment it opens, and playback reads as the author's: left alone it
refuses every capture for good. So `playback.set` plays or pauses like the play button (it writes
`PlayData.playLevel`, never `PlayerService.Pause`, which is the game's pause and also stops the inframe
services), refused only by `UserActivityMonitor.IsHandsBusy` (`IsAuthorBusy` minus playback), and
`level.open`/`level.create` leave the level they opened paused. The tool description asks the AI not to
pause playback the author watches on purpose. `music.play` is refused (`reason: muted`) while the
editor's audio is muted, before anything plays.

## Navigation and launch

The AI can leave the screen it finds, which `LEVEL_MCP_PLAN_COMPLETED.md` excluded and
`Docs/Plans/MCP_APP_CONTROL_PLAN_COMPLETED.md` added on the author's request.

- **The launch-argument line is the interface.** `app.navigate` takes one line in the command line's
  syntax (`Docs/LAUNCH-ARGUMENTS.md`, `DocsPublic/en/docs/1_game/12_launch-arguments.md`).
  `Services.Root`'s `AppNavigationService` parses it with `LaunchArgsParser`, re-arms the pending
  requests through `LaunchArgsService.Request` (exactly what the constructor arms from the process
  line) and swaps with `ScopeManager.Load`, so a navigation is a launch minus the restart and there is
  no second navigation path. The screen already up is rebuilt, as a launch would. `Args` stays the
  process line.
- **The request is armed as the incoming scope opens** (`ScopeManager.OnLoad`), never before the swap:
  the outgoing screen lives on for `FramesToPaintLoadingScreen`, and an editor browser in it took the
  level, started loading it in a scope about to die, and the load's `LevelOpened` hit a disposed
  subject (`ObjectDisposedException`, the new editor never learning a level was open). `EditorService`
  also ends a load silently once disposed. **With a level target the call waits** until the target is
  taken and the busy slot released, up to `AppNavigationService.LevelTargetWaitSeconds`; a target
  nothing matched is dropped (`LaunchArgsService.DropPendingLevel`) and reported as a warning, since
  `--level` takes an id or a folder, not a display name. `app_launch` likewise waits for `levelId` in
  the status when its line holds `--editor --level`.
- **Process switches are refused** (`invalid_params`): `--autosave`, `--suppress-game-saves` and
  `--frame-stats` answer the process and are read once. `app_launch` passes them.
- **Leave guards.** A screen adds one through `AppNavigationService.AddLeaveGuard` while its scope
  lives: the editor's `EditorLeaveGuard` refuses `user_busy` on `UserActivityMonitor.IsWriteBlocked`
  and `unsaved_changes` on `LevelDirtyService.IsDirty`; the game's `GameLeaveGuard` refuses
  `user_busy` while `PlayData.playLevel` is set and no bot plays. A swap in flight
  (`ScopeManager.IsSwapping`) or a taken busy slot is `busy`. The answer comes once the swap ends; a
  load the author cancels is `refused`.
- **`--game` from the AI is an ordinary run** and records statistics (`LaunchSource.Menu`); the tool
  descriptions and the server instructions say it starts one only when the player asks.
- **`app_launch` is the server's own** (`BH.MCP/GameLauncher.cs`, no bridge method): it refuses
  `refused` while the endpoint file names a live pid AND while any process runs the located executable
  (`GameLauncher.RunningGamePid`) - a game with MCP off writes no endpoint, and checking the file alone
  started a second copy. It finds the game beside itself (a sibling with a
  `<name>_Data` folder on Windows and Linux, the enclosing `.app` on macOS, or `--game-exe`), starts it
  detached from its own stdio (shell execute; `open -n`; `sh` with `setsid` and `/dev/null`), and waits
  `GameLauncher.EndpointWaitSeconds` for a fresh endpoint file. A server in `BH.MCP/bin` has no game
  beside it and answers `not_found`. The game's own MCP setting is still the consent: off, the game
  starts and the call ends `not_connected`.
- **`AgentLaunchLine.Split`** (SDK) is the one tokenizer for a line, used by the game's parser and by
  the server's start on Linux and macOS.

## Two frames, one picture

There are two ways the AI sees a frame, and they are deliberately different:

- **The probe** (`AgentFrameProbe`): a second `LevelFrameStateBuilder` + `LevelFrameState` over the
  editor's own `LevelState`, built at any frame on the main thread, invisible to the author and
  independent of the playhead. Sound because every `Build` completes on the main thread. It yields
  data (`cursor_resolve`, `object_explain`, `frame_stats`) and a CPU-drawn SCHEMATIC
  (`view_schematic`, `shapes_atlas`); allocated on first use, reused until the revision moves,
  disposed with the scope. A world-space key builds it fresh, never from the cache.
- **The live player** (`AgentCaptureService`): real pixels come ONLY through the shared playhead,
  rendered as the author sees it. A capture seeks, hides the overlays
  (`EditorPreviewModeService.SetExporting`), renders `AgentRules.EffectSettleFrames` times and keeps
  the last (the first render after a seek shows the previous moment), then restores per
  `AgentLocalSettings.PlayheadAfterCapture` (`Return` or `FollowAi`) through `AgentPlayheadGrip`. The
  framing is the level camera, as in Video Export. With `compare` (a shape carrying a reference
  texture, kept inactive) the capture is scored against that texture stretched over the shape's
  probed corners (`AgentCaptureMath.Compare`; the texture is read back through a `RenderTexture`, so
  a non-readable one compares too) and the differing pixels are tinted.

`object_explain` answers `covered` after every other reason: drawn, but an opaque shape nearer in
draw depth (the frame's layer is the layer times `ValueRules.LayerCoefficient` plus the tie-break, so
nearer is smaller, as `SchematicRenderer` sorts) that fills its whole rect - the catalog `Square` or a
four-corner level shape on its box (`ExplainService.FillsRect`) - holds all four of its corners.

No second camera for the cursor, no second ECS entity set. The probe reads answer `prefab_mode` inside
a template, because the frame they build is the level's.

## The AI flag

The first AI write that changes a level sets `LevelMeta.LevelAiGenerated` to `AiGeneration.Yes`
inside the SAME operation: the parser appends an `OpMetaLevelAiGenerated` step to every batch (and a
generator run's batch) unless the level already says `Yes`, so the flag and the change are one undo
step. `raw.set` carries it in its snapshot. `resource.import`, `validate.fix` and `command.run` do not
set it.

## No model bump

Nothing here changes an on-disk model, so nothing takes a generation (root `AGENTS.md`, Rule 11):

- **Settings** live in the `mcp` section of the machine-local `local.json` (`AgentLocalSettings`,
  through `LocalSettingsService`), which is not an SDK model. `UserSettings` is untouched.
- **The level's `ai/` folder** (`FileNames.AiDirectory`: `CONTEXT.md`, further `.md`/`.json` files,
  `manifest.json`) is a set of extra files beside the level, which the loader ignores; `AiFolderRules`
  says what may live there and `AiFolderManifest` is a plain DTO, not a `[GenerateModel]` model. It
  is created only by `context.write`, travels with an unprotected archive or Workshop upload unless
  `share` is false, and is never packed in a protected export mode (`LevelArchiveBuilder`).
- **The endpoint file and the audio-analysis cache** under `persistentDataPath/mcp/` are the bridge's
  own files. The protocol DTOs never reach a level file.

## The server and the trim rule

The shipped binary is self-contained, single-file and trimmed (`TrimMode=partial`). Trimming
removes everything reached only through reflection, which decides how the server is written:

- **Tools are registered one by one** with `WithTools<T>(toolJson)` in `Program.cs`.
  `WithToolsFromAssembly()` finds no tools in a trimmed binary. Every tool class is NON-static, which
  `WithTools<T>` needs to keep the type.
- **Every tool parameter type is listed in `ToolJsonContext`** (source-generated `System.Text.Json`
  metadata, passed to every `WithTools<T>`). A trimmed binary has no reflection-based JSON, and a type
  missing there crashes the server at start, not at the call.
- **The publish shape is set in `BH.MCP.csproj`** whenever a runtime identifier is given, never as
  `-p:` flags: a command-line property is global, reaches the netstandard SDK through the
  ProjectReference, and fails there (NETSDK1124). The command is
  `dotnet publish BH.MCP/BH.MCP.csproj -c Release -r <rid> -o <dir>`.
- **Inside the game the server compiles against the game's SDK**, not its own `BH.SDK` submodule:
  `BH.MCP.csproj` looks for a `BH.MCP.host.props` in a folder above its repository, and the one in the
  project root sets `BhSdkDir` to `Assets/Plugins/BH.SDK/`. A build prints which SDK it took. So a
  shipped server always speaks the protocol its game ships; the nested `BH.SDK` stays uninitialized
  here and is only for the server's standalone build. A protocol change is three repositories (SDK
  messages, the server tool, the game handler and both submodule pointers), and a breaking one raises
  `AgentProtocol.Version`, which `hello` compares.
- **The server has its own version** (`pv`, `<Version>` in `BH.MCP.csproj`), released from its
  repository by a `pv<X.Y.Z>` tag (its README, "Versions and releases"). Those binaries are for use
  outside the game; a game build always publishes its own copy from the submodule.
- **stdout is the MCP transport**: every log line goes to stderr, which only the client that started the
  server sees, and to the shared `<persistentDataPath>/mcp/logs/server.log`, one line per tool call.
  Started by hand (stdin not redirected), the server is a viewer of that file instead of a server that
  waits on the keyboard. The server's README, "Logs".

The server holds no docs but one: `guide_get` asks the game, which serves the pages `GuideBuildStep`
rendered from DocsPublic into `StreamingAssets` during the build (`AgentGuideManifest`). Topic `edit`
is the exception, answered by the server itself (`EditGuide`): the reference of `edit_batch`'s values,
tracks and level-wide verbs, kept out of the tool's description so it is not paid on every connect.

## Adding a tool, end to end

1. **DTOs** in the SDK's `Agent/Messages/<Area>Messages.cs`: plain Newtonsoft classes with explicit
   camelCase `[JsonProperty]`, a result deriving `AgentResultBase` (revision, session, scope, hints);
   a list result is `AgentPagedResult`. Never `[GenerateModel]`.
2. **The method constant** in `AgentProtocol.Methods`, `area.verb` (`AgentProtocolTests`
   `MethodNames_AreUnique_AndAreaDotVerb`). A new refusal is an `AgentErrorCode`; a new hint an
   `AgentHintKey`.
3. **The handler** in the game, registered through `AgentHandlerRegistry.Register`: an editor handler
   in `Services/GameEditor/Agent` (registered by `EditorAgentHandlers`, its write guards from
   `AgentWriteGuards`, a write inside `BeginAiWrite()` and through `LevelEditor.Execute`), a
   screen-independent one in `Services.Root`. A refusal is thrown as `AgentException`.
4. **The server tool**: a method on the area's class under `BH.MCP/Tools/`,
   `[McpServerTool(Name = "area_verb")]` with a `[Description]` on the method and on every parameter
   (what, units, cost), forwarding through `BridgeTool.ForwardAsync`. A new class goes into
   `Program.cs` (`WithTools<T>(toolJson)`) and into `ToolTests`' class list; a new parameter type into
   `ToolJsonContext`.
5. **The `ToolTests` row** in `Calls()`: the tool, the method it must reach and the params it must
   send. `EveryBridgeMethod_HasATool_AndNothingElseIsExposed` fails until the method and the row both
   exist; `EveryToolClass_IsNonStatic_AndEveryToolAndParameterIsDescribed` checks the descriptions.
6. **The docs**: the README's tool table and, when the author can see the difference, the public page.

## The server in a build

`Services.Editor`'s `Build/AgentServerBuildStep` publishes the server into every PC player build with
the Editor's own bundled `dotnet` (`EditorApplication.applicationContentsPath`, `DotNetSdk/`).
`Build/AgentServerLayout` decides what goes where; `Services.Shared`'s `AgentServerFiles` owns the
binary name (`ProductName`), the runtime identifiers and the folder relative to the player root, and both the layout
and the Settings "Copy client config" button (`McpClientConfig`) resolve through it, so the build
writes exactly where the player looks (`AgentServerLayoutTests`).

| Build target | Runtime identifiers | Binary |
|---|---|---|
| `StandaloneWindows64` | `win-x64` | `<folder of the .exe>/BH.MCP.exe` |
| `StandaloneLinux64` | `linux-x64` | `<folder of the executable>/BH.MCP` |
| `StandaloneOSX` | `osx-arm64`, `osx-x64` | `<Game>.app/Contents/Resources/mcp/<rid>/BH.MCP` |
| anything else | none | mobile, consoles and the web carry no server |

- **Preprocess refuses** a server-carrying target when the bundled `dotnet`, the server project
  (`AgentServerFiles.ProjectFile`) or `AgentServerFiles.HostPropsFile` is missing, **then publishes**
  each runtime identifier into the project's `Temp/AgentServer/<rid>`, because only preprocess can
  stop the player being written. Build servers are off for the call, so no MSBuild node outlives it
  holding the redirected output open. A failure (an exit code, `AgentServerBuildStep.PublishTimeout`,
  a missing binary) is logged in full through `BHLogger` and thrown as `BuildFailedException` quoting
  the output's tail, and no player is built.
- **Postprocess copies** only the binary from `Temp/AgentServer/<rid>` into the player (the publish
  folder also holds a `.pdb` and the SDK's XML docs). It cannot publish earlier than preprocess and
  cannot copy earlier than postprocess: a macOS `.app` exists only once the player is written.
- **A server running from the build folder is killed** before the copy (`StopRunning`: every process
  whose image is that exact binary), and the old binary deleted. An MCP client pointed at a test build
  keeps one running, and on Windows a running image cannot be deleted or overwritten; the client
  reconnects (`/mcp` in Claude Code) to get the new server. Nothing is renamed aside.
- **In the Editor** Copy client config points at `BH.MCP/bin/publish/<rid>/`, which the README's
  publish command fills (run from `BH.MCP/`).
- A macOS build carries both architectures, so one bundle serves Apple silicon and Intel; the player
  picks by `RuntimeInformation.OSArchitecture`. Signing and notarising the macOS server is not done.
