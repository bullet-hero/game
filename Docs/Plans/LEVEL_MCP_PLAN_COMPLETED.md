# Level MCP - an AI co-author inside the live level editor (master plan)

## Goal

Any MCP client (Claude, Codex, anything that speaks MCP) can build and edit a level in the RUNNING
in-game level editor while the author watches every change happen, through a server that ships with
the PC build: it reads the level in the AI's own terms, writes only through the editor's operations,
sees the level both as data and as pixels, works with the music without hearing it, and keeps a
per-level context file so the next session continues where the last one stopped.

## How to read this file

This is a MASTER plan: the architecture, the contracts every phase shares, and the phases in order.
Every phase has Files, Steps and Verification and is executable as written, in order.

- **Prerequisite: `Docs/Plans/OPERATION_SAFETY_PLAN_COMPLETED.md` lands before Phase 1.** The AI batch relies on
  its contract: `LevelEditor.Execute` applies before it records and returns `bool`, a throw or a
  refusal records nothing, operations report `WasRefused`, `OpGroup` is atomic.
- Phase 0 is the spikes. All four have run and passed (S2 on 2026-10-10, S1/S3/S4 on 2026-10-11);
  results are recorded under each.
- Phases 2-6 open with a `Depends on` line. If a spike or an earlier phase found something that
  contradicts it, STOP and say so (the `execute-plan` skill). Do not improvise around a failed
  assumption.
- Phase 7 is later work, deliberately not planned in detail.
- When a phase finishes, append a `> **Progress (date)**` note under its heading (the shape
  `VIDEO_EXPORT_PLAN_COMPLETED.md` uses) naming what landed and every place the code forced a
  different shape than the text. The file takes `_COMPLETED` only when Phase 6 is done.
- This file was fact-checked against the code on 2026-10-10 by three independent read-only passes;
  the corrections are folded in. Line numbers are "~" because the code moves.

## Context

### Why

Bullet Hero is built as an engine for its genre, and the editor is its centre. An AI that builds
levels WITH the author, not instead of them, is the natural next layer: the AI is a layer between the
editor and the player, autonomous as usual, but taking the author's remarks into account.

The design follows what verifiably works for AI-made, music-synced content today (studied in the
conversation that produced this plan: `mexicat/pdoom-video` and its write-up, `JohnHeibel/PDoomVideo`,
the hyperframes `music-to-video` skill):

- **The AI never listens.** It works from an analysis turned into numbers (tempo + phase, beats,
  downbeats, named sections, per-band onsets with strength, 0..1 envelopes) plus a prose `notes`
  field carrying the uncertainties, and it checks timing by LOOKING at plots with the grid drawn on.
- **Content is addressed musically** ("last beat before the drop", "bar 17"), never by literal
  seconds, and resolved to time by a deterministic function.
- **Verification is visual:** stills, contact sheets (filmstrips) around key moments, and the human
  as director reviewing and remarking.
- **A guessed tempo is the classic failure** (a hard-coded 88 BPM against a measured 132): fit quality
  and ambiguity are reported, and the human can override.

### Decided in conversation (2026-10-09/10) - not open for the executor

1. **Not headless.** The AI drives the RUNNING editor. There is ONE model (`Level`/`LevelMeta`/
   `LevelState`) and ONE `OperationGraph`; the AI writes only through `LevelEditorOperation`s, so the
   author sees every change, undo works, and `LevelEditor.IsLocked` is respected. No second copy of
   the level exists anywhere.
2. **Two frames, one picture source.** The logic core (`LevelFrameStateBuilder.Build`) runs a second
   time for the AI's own cursor - a second `LevelFrameState` at any frame, invisible to the author.
   It yields data and a CPU-drawn SCHEMATIC. **Real pixels come only through the shared playhead**,
   rendered exactly as the author sees it. A GPU sketch of the AI cursor is Phase 7. No second camera
   for the cursor, no second ECS entity set, no TagManager edit.
3. **One playhead, the author has priority.** The AI may take the playhead only while the author is
   idle; any author input during an AI capture aborts it (`preempted`). After a capture the playhead
   RETURNS to where the author left it (default); a setting switches to "follow the AI". The setting
   lives in a new **MCP** section of the settings screen's Game Editor tab.
4. **Audio:** basic analysis is pure C# in the SDK over PCM read from Unity (`AudioClip.GetData`).
   Heavy analysis (stems, lyric alignment) is optional, external, Phase 7.
5. **Level context lives in the level:** an `ai/` folder in the level folder holding `CONTEXT.md` and
   any other AI files, **created only when the AI actually has something to write**. It travels with
   the level archive **by default**; the author can opt a level out.
6. **The AI has every author capability except irreversible or outward ones.** Forbidden to the AI:
   Workshop publishing, deleting a level or any file, writing over ANOTHER level or file. Saving the
   open level and creating new levels are allowed.
7. **Any MCP client.** No reliance on CLAUDE.md, CODEX.md, skills or any client-specific feature:
   server `instructions` + a `guide` tool + hints inside tool results carry the context.
8. **PC only.** The bridge code compiles on every platform and simply never starts on mobile.
9. **The MCP server's source lives in the SDK repo** (`Assets/Plugins/BH.SDK`), the binary ships with
   the game build. Protocol DTOs live in the core SDK (netstandard2.1); the server is a separate net8
   project in a tilde folder Unity never imports.
10. **AI-generated flag:** the first AI batch that changes a level sets `LevelMeta.LevelAiGenerated`
    to `AiGeneration.Yes` inside that same batch (one undo step with it).

Proposed while writing this plan and **confirmed by the author on 2026-10-10** - as binding as 1-10:

11. **`ai/` is NOT packed in the protected export modes.** In `FolderProtected` only the level document
    is encrypted (`DocsPublic/en/docs/2_editor/7_reference/13_export-and-protection.md`), so `ai/` would
    ship as plaintext design notes beside an encrypted level - the opposite of what protecting asked
    for. Unprotected archives and Workshop uploads carry it by default (decision 5).
12. **In Prefab Mode, Phase 1 refuses AI writes** (`prefab_mode`); Phase 2 adds Prefab Mode support.
    A batch would otherwise land in the template (`PinScope` uses `ActiveObjectScope`) while the AI
    believes it is editing the level.

### Facts from the code this plan builds on

Playhead and transport:
- `Services/Root/Models/PlayData.cs` owns `playLevel`, `timeLevel`, `speedModifier`, `frameLevel`,
  loop range. `PlayerService` (`Services/Root/Services/PlayerService.cs`) ticks it and offers
  `SeekFrame(int)`, `Resume`/`Pause`/`Stop`, `ForceUpdate()`; observables `LevelTimeSimulated`,
  `LevelSimulated`, `ForceUpdated`, `LevelInitialized`, `LevelDisposed`.
- Author input signals: `GizmosInputService.IsDragging` (public); `TimeArrowDrawer` has a private
  `_dragging` and `CurrentFrameChanged` (user drags/scrubs only) - **five instances**, one private field
  per `Audio/Beat/Events/Level/LocalTimelineView`, none DI-registered; `BaseTimelineView
  .HorizontalAreaScrubbed`; `EditorInputCameraView` tracks pointers in a private `_entries`
  dictionary; `UIFocusUtils.IsEditingText(VisualElement)` (`Services/Shared/Utils/`). No "play
  pressed" event: poll `PlayData.playLevel`.
- `VideoExport/VideoExportSession` is the precedent for taking the editor over (saves/restores
  `timeLevel`, `playLevel`, speed, loop, audio mute, post-processing, effects, seed; seeks through
  `PlayerService.SeekFrame`; hides overlays via `EditorPreviewModeService.SetExporting(true)`).
- `VideoExport/VideoFrameCapture` owns a hidden camera copied from main, a render target, excludes
  itself from `OverlayUICompositeFeature`, places itself from `frame.FrameInstances.CameraTransform`,
  reads back through `AsyncGPUReadback`. No production code encodes PNG.
- Effects on seek: `PlayerService.ForceUpdate` -> `EffectsProvider.ForceRefreshAll` replays particles
  from a quantised window; the same target gives the same picture, approximately equal to continuous
  playback.

History and operations:
- `LevelEditor.Execute` (`GameEditor/LevelEditor.cs`): records (`OperationBuffer.Add`) BEFORE it
  applies, deliberately (the history budget lag, `OperationGraph.cs` ~55); after
  `OPERATION_SAFETY_PLAN` it retracts that node when `Redo` throws or `WasRefused`, and returns `bool`.
  Operations reach `OperationPool` only through their own `Init` (`Construct` injects `StateBuilder`,
  `PrefabMaterializer`, `Settings`); `OperationPool` discovers subclasses in every loaded assembly and
  needs a public parameterless constructor; `OperationPool.Release` releases a composite's `Children`
  first, then the composite (whose `Reset` must NOT release them - `OpGroup.cs` ~65). Events: `UndoApplied`/`RedoApplied` each ALSO fire `AnyApplied`.
  `OperationBuffer.BufferUpdated` fires on Execute, Undo, Redo, every history-jump step, and Clear
  (`LevelDirtyService` listens to it). `OperationHistoryJumpService` exposes only `ProgressChanged`/
  `IsRunning`.
- `OpGroup` + `GroupBuilder` (`Services.GameEditor/Utils/GroupBuilder.cs`): `Add<T>()` only RENTS; all
  children are `Init`ed before `Commit()`, which executes once; a single child executes UNWRAPPED.
  Therefore a `GroupBuilder` cannot reference an id created earlier in the same group:
  **`CreateObjectOperation` mints its `ObjectId` inside its first `Redo`** (`CreatedObjectId` is
  `ObjectId.Null` until then; `Docs/Editor/PREFAB_MODE.md`, "Adding, placing and packing: three
  gestures", states it). This is why the AI batch is
  its own composite (`OpAgentBatch`, Phase 1) and not a `GroupBuilder`.
- The History tab draws the NODE, not the operation: `LevelHistoryView.ResolveName` reads
  `row.Node.NameKey`, copied onto the `OperationNode` in `OperationGraph.Add` (because pooled ops are
  reset on eviction) and cleared in `OperationNode.Reset` and `OperationGraph` (~line 385).
- `OpLevelCreate{Rect,Shape,Text,Effect}Object.Init(startFrame[, layer][, parentId][, position])`:
  `layer` is a SEARCH START for `FindFirstFreeLayer`, not the final layer; the span is chosen by the op
  (parent's span anchored at both ends, else one second); name, duration and shape are not parameters.
  The size seed is applied inside the op. `EditorView.OnAddShape` (~line 1245) and `CreateHere<T>`
  (~line 1378) are the editor's own creation paths.
- `EditObjectOperation<TValue, TObject>.Init(ObjectId, TValue)` is the shape of `OpLevelObjectName`
  (`string`), `Layer` (`int`), `Active` (`bool`), `Span` (`FrameSpan`), `ShaderType` (`ShaderType`,
  `TObject` = `ShapeObject`), `Text` (`IString`, `TObject` = `TextObject`); a wrong object type throws
  `InvalidCastException` in `Redo`. `OpLevelObjectShapeId.Init(ObjectId, ShapeId)`.
  `OpLevelObjectParent.Init(ObjectId, ObjectId)` RE-SOLVES the local layer to keep the global one.
  `OpLevelDeleteObject.Init(ObjectId)`; `DeleteSelectionService` first expands to the subtree
  (`ObjectSubtreeUtils.CollectIds`, deepest last).
- Keyframes: one structural op per track with `InitAdd(id, frame)` (copies the nearest key's value,
  default ease), `InitRemove(id, frame)`, `InitMove(id, src, dst)`; a value op
  `Init(id, frame, TKeyframe whole)`. "Add with a value" = both in sequence (`ClipboardService` ~line
  651). Types come from `KeyOperationTypes.GetStructural/GetValue(KeyTrack, obj)` (`KeyTrack.Color`
  resolves to shape or text colour by object type). Audio keys (`volume`, `stereoPan`) are keyed by
  `AudioId` through `AudioKeyOperationTypes`. Frames are LOCAL to the owning span.
- `OpRunGenerator.Init(IScopeGenerator, object parameters, int startFrame, int endFrame, ObjectId
  parent, int layer, uint seed, ObjectId[] selection = null, string groupName = null, bool
  splitLayers = false)`; `GeneratorExternalInputsService.Fill(object parameters)` is public and
  UI-free; `GeneratorFormBuilder` reflects public instance FIELDS ordered by `Hints.Order`;
  `GeneratorHints.Visible` is a `Func<object,bool>`.
- `OpLevelRawEdit` is a whole-level snapshot and Raw validates nothing on purpose
  (`Docs/Editor/RAW_TAB.md`, "Nothing here validates anything") - never the AI's normal write path.
- `ValueClampReporter` (`GameEditor/Composites/Fields/`) is called only by UI widgets; no operation
  clamps. The AI's verbs therefore clamp and report themselves.

Frames and geometry:
- A second `LevelFrameStateBuilder` + `LevelFrameState` over the same `LevelState` is sound because
  every `Build` completes on the main thread (`Docs/Bots/REFLEX_BOT.md` §6). Allocation and growth
  template: `Bots/Warm/WarmBake.cs` ~142-144 (`new LevelFrameStateBuilder(playerSettings)`,
  `new LevelFrameState(playerSettings.Resolve(capacities))`) and ~446-448
  (`_scratch.EnsureCapacity(_playerSettings.Resolve(FrameCapacities.Scale(required,
  _playerSettings.GrowthFactor))).Any`).
- `LevelFrameState`: `FrameIds` (`Ids`, `Id2Index`, `ShapeIndex2Index`, `ShapeSpace`, `Required*`),
  `FrameInstances` (`GlobalTransforms` as `RectTransform2D` - `position` is the PIVOT point,
  `CameraTransform`), `FrameShapeInstances` (`ColliderIds`, `MeshIds`, `ShapeMatrices`,
  `ShapeColorMatrices`, `ShapeVisibles`, `ShapeUVs`). Shape index -> object:
  `FrameIds.Ids[FrameIds.ShapeIndex2Index[i]]`, iterating `ShapeSpace` (never `[0, count)`).
- CPU geometry: `levelState.CompositeShapes.CompositeShapes` (`NativeListedHashMap<ShapeId,
  TriangleShapeState>`, built-ins and level shapes), `CollisionUtils.LocalToGlobal(RectTransform2D,
  TriangleShapeState)`, `CollisionUtils.GetAABB`. `ShapeMeshRegistry` maps `ShapeId` -> mesh id one
  way only.
- `FrameSpanFitMath.TryResolve(IObjectScope, ObjectId, out FrameSpan)` and
  `LayerMath.GetGlobalLayer(ObjectId, IObjectScope)` live in `Core/Utils/`.
- `RectTransform2D` lives in the engine-only `BH.SDK/UnityExtensions` (excluded from
  `BH.SDK.csproj`); `Apply` composes `position = R(parent.rot)*(position*parent.scale) + anchorLocal
  + parentCenterPoint` with `anchorNormalized = lerp(anchorMin, anchorMax, pivot)`. Roots are not
  composed (global = local).

Time and values:
- `FrameUtils` is `BH.Shared` (Unity), not the SDK. Its `ToFrame` is
  `floor(time * fps + FrameRules.DeltaFramerate) + FrameRules.MinFrame`; a duration uses the
  `ToFrameCount` form (no `+ MinFrame`). `FrameRules` and `FrameSpan.ToLocalFrame/ToGlobalFrame` are
  SDK.
- Polymorphic value families (`BH.SDK/Models/Interfaces/Values/`): `IFloat`, `IInt`, `IVector2/3/4`,
  `IColor3`, `IColor4`, `IString`, `IScreenLimit`, `ILicense`; keyframe-level `IColor4X4Key`
  (`Color4Key`, `Color4X4Key`, `ColorHorizontalKey`, `ColorVerticalKey`, nesting `IColor4`); effect
  families (`IEffectAngle/Color/Scale/Shape/ShapeSpread`). Implementations are sealed partial
  classes with parameterless constructors and `[JsonProperty]` get/set properties; members can be
  nested polymorphic values and lists (`StringLocalized.Strings`). Theme colours are
  `Color3ThemeRef`/`Color4ThemeRef` with `ThemeColorIndex` in `ValueRules.Min/MaxThemeIndex` - a slot
  of whichever theme is active, not a theme id. `ReflectionUtils.GetImplementations` (what
  `RawTypeCatalog` uses) is `BH.Shared` on `UnityEngine.Assemblies` - not usable from the SDK.

Settings, files, archive:
- `UserSettings` is a `[ModelGeneration]` root; adding a member there is a generation bump. The
  machine-local `local.json` (`Services.Shared/Storage/LocalSettingsService`, `Get<T>(section,
  fallback)` / `bool Set<T>(section, value)`, lock-guarded, atomic write, registered in `RootScope`)
  is NOT an SDK model and takes no generation. **All MCP settings go there; this plan changes no
  on-disk model and takes no bump.**
- Settings sections not bound to `UserSettings` already exist: `CacheCleanupView`,
  `ProfileTransferView`, `StorageAccessView` in `Services/Root/ViewsUnmanaged/`, registered with
  `RegisterViewUnmanaged` in `RootScope` and adopted by `SettingsView`.
- `EditorService.LoadLevelAsync(LevelMetaInfo, CancellationToken)`, `CreateLevelAsync(Level,
  LevelMeta, SerializationType, SerializationType, CancellationToken)`, `Save(CancellationToken)`
  each take the busy slot THEMSELVES and return silently when it is taken (`TryEnter` is not
  reentrant). Outcomes come from `EditorService.LastLoadResult`, `HasOpenLevel`, `LevelOpened`/
  `LevelSaved`. `EditorLevelsView` (~140-179) adds: a Copy dialog for non-writable sources, a
  passphrase modal, an update window for `ProtectedLoadResult.Newer`, then hides `EditorSettingsView`.
  `EditorCreateLevelView.OnCreateLevel` (~433-477) is the full create path (generator ->
  `CommitStagedAudio` -> archive resources -> `MaterializeImportedPrefabs` -> `CreateLevelAsync` ->
  `ReportInterop`). A new level's folder is `levels/<fresh LevelId>`.
- A level folder = `level.*`, `metadata.*`, `logo.*`, `resources/`; the loader ignores extra files.
- `LevelArchiveBuilder.BuildAsync(Level, LevelMeta, IContentStore levelStore, CancellationToken)`
  packs only the logo and model-referenced resources (`_packedStorePaths`, `Reserve`/`_takenNames`),
  sorts by `ArchivePath`, pins mod times; anything else is counted by `CountUnreferencedAsync`
  (recursive) as `archive.unreferenced_dropped`. Workshop staging uses the same builder. The importer
  `LevelArchiveService.CopyResourcesAsync` (~235-257) writes every non-document payload path through
  `DirectoryContentStore.OpenWriteAsync`, which creates subfolders - so `ai/...` would import with its
  path intact when "import resources" is on. `LevelCopyService` copies only model-named files by
  design (sources may be unlistable APK/StreamingAssets locations); Workshop-subscribed levels are
  read in place and become editable only through that copy.
- `ContentHashUtils.Sha256(Stream)` (SDK `Utils/`). `FileLoaderService.WriteTextAtomic(path, text)`
  (Core). `Assets/StreamingAssets/` exists (committed `levels/`); `.gitignore` ignores only
  `StreamingAssets/aa*`.

Audio and beats:
- The editor session always loads `DecompressOnLoad` (`AudioLoadPlanner`), so `GetData` works.
  Nothing is streamed. No onset/FFT/BPM code exists; `BeatTapService` is the manual tapper.
- `GameEvents.Beats` = `List<BeatSegment>` (`FrameSpan Span`, `float BPM`, `float Offset` frames from
  span start, `int BeatsPerBar`, `Name`, `Color4`), non-overlapping. `BeatMath.FramesPerBeat(bpm,
  fps)`, `TryGetSegment(segments, frame, out seg)`, `IsDownbeat(seg, beatIndex)` (0-based within ONE
  segment), `CollectBeats(...)`. No bar numbering across segments exists. `OpLevelBeatAdd.Init(FrameSpan,
  bpm, offset, beatsPerBar)` refuses on overlap or `MaxBeatEvents`; `OpLevelBeatBpm/Offset/
  BeatsPerBar` are `Init(int startFrame, value)`; `OpLevelBeatRemove.Init(int startFrame)`,
  `OpLevelBeatSpan.Init(int startFrame, FrameSpan)`, `OpLevelBeatSplit.Init(int, int)`.

Layers, SDK, packaging:
- No new asmdef is needed: transport in `Services.Shared`, editor handlers and verb steps in
  `Services.GameEditor`, the domain composite and its step interface in `GameEditor`, protocol in the
  core SDK, transform inverse in `BH.SDK/UnityExtensions`. `KeyOperationTypes`,
  `LevelKeyOperationTypes`, `AudioKeyOperationTypes` are `Services.GameEditor/Utils` (so steps cannot
  live in `GameEditor`); `ObjectIdBudget`, `ObjectSubtreeUtils`, `HierarchyMath` are `Core/Utils`. Tests go into existing test assemblies (`GameEditor.Tests`,
  `Services.GameEditor.Tests`, `Services.Shared.Tests`, `Services.Root.Tests`, `BH.SDK.Tests`, the
  SDK's `UnityExtensions/Tests`). The server's test project is a `.csproj`, not an `.asmdef`.
- No socket/HTTP/pipe code exists in the game. JSON is Newtonsoft everywhere.
  `Application.persistentDataPath` is main-thread only.
- `BH.SDK.csproj` (netstandard2.1, C# 9) compiles `**\*.cs` minus `Exclude="Roslyn\**;
  UnityExtensions\**;Tests\**;Samples~\**;bin~\**;obj~\**"` and references SharpZipLib 1.4.2.
  `Directory.Build.props` redirects every project's output to its own `bin~`/`obj~`.
  `Samples~/ConsoleSmoke` is the existing net8 executable shape.
- **The machine's `dotnet` is the SDK bundled with Unity** (`<Unity>/Editor/Data/DotNetSdk/dotnet`,
  SDK 8.0.318 here), i.e. `EditorApplication.applicationContentsPath + "/DotNetSdk/dotnet"`.
- `Services/Editor/Build/BuildSpecSceneProcessor.cs` implements `IPreprocessBuildWithReport` +
  `IPostprocessBuildWithReport`; a postprocess step cannot stop the player being written (only fail
  the report), so checks that must stop a build go in preprocess.

### What this must not break

- Undo/redo semantics and the History tab; `IsDirty` exactness.
- The author's own input: nothing the AI does may steal a drag, a text field, or play mode.
- Any on-disk format. This plan adds files (`local.json` section, `ai/` folder) and no model member.
- Mobile builds: the code compiles there and stays inert.
- Archive determinism for levels WITHOUT an `ai/` folder: byte-identical output to today.

## Architecture

```
MCP client (any) --stdio--> bh-mcp (net8, SDK repo Mcp~/, shipped in the build's mcp folder)
                              |  reads <persistent>/mcp/endpoint.json (port, token, pid)
                              |  TCP 127.0.0.1, newline-delimited JSON-RPC 2.0
                              v
game:  Services.Shared/Agent    AgentBridgeService (socket thread -> main-thread queue),
                                AgentHandlerRegistry, AgentLocalSettings
       Services.Root            session handlers; ViewsUnmanaged/McpSettingsView
       Services.GameEditor/Agent  editor handlers (registered while EditorScope lives):
                                EditorAgentSession (revision, change log), AgentBatchRunner,
                                UserActivityMonitor, PlayheadScrubTracker, AgentFrameProbe,
                                AgentCaptureService, AudioAnalysisService
       GameEditor/Agent         OpAgentBatch (transactional composite) + the IAgentStep contract
       Services.GameEditor/Agent/Steps  the verb implementations (they need KeyOperationTypes &
                                co., which live in Services.GameEditor/Utils)
       BH.SDK/Agent (pure)      protocol DTOs, AgentValueCodec, TimeAddress, MusicGrid,
                                Imaging (PNG, raster, pixel font, contact sheet), guide manifest
       BH.SDK/Services/AudioAnalysis (pure)   FFT, envelopes, onsets, tempo fit, sections
       BH.SDK/UnityExtensions/Transforms      RectTransform2DMath.WorldToLocal
```

**Why a separate server process.** MCP clients launch servers as processes over stdio. The official
C# SDK (`ModelContextProtocol`) targets modern .NET and is not something to load into an IL2CPP
player. The server is thin: it forwards tool calls to the bridge and formats results. All editor logic
lives in the game; all pure logic lives in the SDK so the game, the server and `dotnet test` share it.

**Why raw TCP and not HTTP/WebSocket.** A browser cannot speak raw TCP, which removes the
DNS-rebinding class of attacks a localhost HTTP server has. Bound to `127.0.0.1` only, protected by a
per-session random token in the endpoint file (user-profile directory), one client at a time.

**Threading.** The socket lives on its own thread. Every request is queued and executed on the main
thread by an `ITickable`, strictly one at a time. Nothing in a handler touches Unity off the main
thread except pure SDK work explicitly moved to the thread pool (audio analysis). The endpoint path is
computed on the main thread at start (`persistentDataPath` is main-thread only).

**The model rule.** Handlers never write `Level`/`LevelMeta`/`LevelState` fields. Every write is an
operation executed through `LevelEditor.Execute`.

**Revisions.** `EditorAgentSession` keeps a monotonically increasing `revision`, bumped on
`OperationBuffer.BufferUpdated` (it already covers Execute, Undo, Redo, every jump step and Clear -
subscribing to `UndoApplied` AND `AnyApplied` would double-count) and on `EditorService.LevelOpened`;
plus a `sessionId` (new GUID per opened level). Every read returns both. Every write requires
`expectedRevision`; a mismatch returns `stale` with the current revision.

**Author priority.** `UserActivityMonitor.IsAuthorBusy` is true while: `PlayData.playLevel`;
`GizmosInputService.IsDragging`; `PlayheadScrubTracker.IsScrubbing`; `EditorInputCameraView
.AnyPointerDown`; `UIFocusUtils.IsEditingText(root)`; `EditorReadOnlyService.IsReadOnly`;
`BusyGateService.IsBusy`. `Interrupted` (an `IObservable<Unit>`) fires on any transition into busy and
on every `TimeArrowDrawer.CurrentFrameChanged`. Writes are refused with `user_busy` while a gizmo drag
or a scrub is in progress; captures are refused with `user_busy` when busy and aborted with
`preempted` when `Interrupted` fires during one.

## The bridge protocol

All names below are constants in `BH.SDK.Agent.AgentProtocol`; values given here are where they are
defined.

- **Transport:** TCP, `127.0.0.1`, port from `local.json` section `mcp` (`Port`, 0 = ephemeral).
  Frames are UTF-8 JSON objects, one per line (`\n`), max `AgentProtocol.MaxMessageBytes` = 32 MiB.
- **Endpoint file:** `<persistentDataPath>/mcp/endpoint.json` =
  `{ "protocol": 1, "port": 51234, "token": "<32 hex>", "pid": 1234, "gv": "1.2.0" }`, written when
  the bridge starts listening, deleted when it stops. `FileNames.AgentDirectory = "mcp"`,
  `FileNames.AgentEndpointFile = "endpoint.json"` (SDK constants, not a model).
- **Envelope:** JSON-RPC 2.0 (`jsonrpc`, `id`, `method`, `params` / `result` / `error`).
- **Handshake:** the first request must be `hello` with `{ protocol, token, client }`. Answer:
  `{ protocol, gv, sv, mg, sessionId }`. Wrong token -> `bad_token` and close. Different `protocol`
  -> `protocol_mismatch` carrying both numbers, and close. `AgentProtocol.Version` = 1.
- **Method names:** `<area>.<verb>` (`level.outline`, `edit.batch`); MCP tool names are the same with
  `_` (`level_outline`).
- **Errors** (`AgentErrorCode`, string codes in `error.data.code`):

| Code | Meaning |
|---|---|
| `not_connected` | (server-side) no endpoint file or the game does not answer |
| `protocol_mismatch` / `bad_token` | handshake failures |
| `no_editor` | the editor screen is not open |
| `no_level` | the editor has no level loaded |
| `prefab_mode` | Phase 1 only: the author is in Prefab Mode |
| `user_busy` | the author is doing something; retry later |
| `preempted` | the author interrupted a capture or playback |
| `stale` | `expectedRevision` is not the current revision |
| `locked` | `LevelEditor.IsLocked` (read-only mode, history jump) |
| `busy` | the busy gate is taken (a save, an export) |
| `forbidden` | outside the AI's rights (decision 6) |
| `unsaved_changes` | an action that would discard edits; save first |
| `protected` | the level needs a passphrase the AI cannot give |
| `newer_generation` | the file was written by a newer build |
| `refused` | the batch failed validation or an operation declined; `data` names the op index and reason |
| `invalid_params` / `not_found` | caller errors, with a message naming the field |
| `internal` | an exception; message + type, logged through `BHLogger` |

## The tool surface

### Principles

- **Few coarse tools.** One write tool (`edit_batch`) with a verb vocabulary. Tool names explain
  themselves: clients may show the AI only names until it loads a schema.
- **The AI's vocabulary, the file's storage.** World units for positions (from Phase 3), TIME AS GLOBAL
  FRAMES counting from 1 (or seconds, or musical addresses from Phase 4), effective layers. The game
  converts to what the file stores (keyframe frames local to the span, `LocalLayer`).
- **Read small.** Every list pages (`offset`, `limit`, default `AgentRules.DefaultPageSize` = 100, max
  `AgentRules.MaxPageSize` = 500) and filters. Nothing returns the whole level.
- **Compact text, readable names.** Lists are one line per item; single objects are JSON with C#
  member names in camelCase, never the file's short keys.
- **Every result carries `revision`, `sessionId`, `scope` (`level` or `prefab:<id>`), and may carry
  `hints`.**

### Time addressing (`BH.SDK.Agent.TimeAddress`, pure)

A time is a number or a string:
- number or `"f:120"` - a global frame (`>= FrameRules.MinFrame`);
- `"s:12.5"` - seconds -> `floor(s * fps + FrameRules.DeltaFramerate) + FrameRules.MinFrame` (the SDK
  copy of Shared's `FrameUtils.ToFrame`; a parity test in `Core.Tests`, which sees both assemblies,
  runs one table of times and framerates through both and requires equal frames);
- Phase 4 adds `"bar:17"`, `"bar:17.3"` (beat 3 of bar 17), `"beat:64.5"`, `"marker:drop"`,
  `"marker:drop+2bars"`, `"marker:drop-1beat"`, resolved through `MusicGrid` (below).
A duration is `"f:60"`, `"s:2"` (-> `floor(s * fps + DeltaFramerate)`, the `ToFrameCount` form), and
from Phase 4 `"2bars"`, `"3beats"`. A negative time or a duration below 1 frame is a parse error.

### `MusicGrid` (`BH.SDK.Agent.MusicGrid`, pure, Phase 4) - bar numbering across segments

The level's `BeatSegment`s in start order define ONE bar count: bar 1 starts at the first downbeat of
the first segment; each segment contributes `ceil(beatsInSegment / BeatsPerBar)` bars, a partial last
bar counting as one; bars continue across segments with no gap even if segments have gaps between
them. `bar:N.B` = beat `B` (1-based) of bar `N`; `beat:X` = the X-th beat (1-based, fractional allowed)
counting every segment's beats in order. A frame outside every segment has no bar: resolving it, or an
address that lands outside, is `invalid_params` naming the nearest segment. Frame -> `bar.beat` is the
inverse. Tested against a two-segment map with a tempo change and a gap.

### Catalog

| Tool | Phase | Does |
|---|---|---|
| `session_status` | 1 | connected?, screen, level name/id, scope, revision, author busy, AI rights |
| `level_list` | 1 | levels in the editor's list (id, name, writable) |
| `level_open` | 1 | open a writable level; `unsaved_changes` / `forbidden` / `protected` / `newer_generation` |
| `level_create` | 1 | new level through the create path (empty level generator; name, framerate, duration) |
| `level_save` | 1 | save the OPEN level |
| `level_outline` | 1 | hierarchy as indented lines, paged, depth limit, filter by type/name/time |
| `object_query` | 1 | objects active in a time range / by name / by type / under a parent |
| `object_get` | 1 | one or a few objects in full (readable JSON), keyframes summarised per track |
| `keys_get` | 1 | keyframes of chosen tracks, global frames |
| `events_get` | 1 | markers, beat segments, checkpoints, audio tracks |
| `resources_list` | 1 | textures, fonts, audios, prefabs, themes, effects (ids + names) |
| `shapes_find` | 1 | shape ids by form/sector/thickness or name fragment (`ShapeCatalogService`) |
| `edit_batch` | 1 | the one write tool - see below |
| `history_get` / `history_undo` / `history_redo` | 1 | the history, AI batches marked |
| `changes_since` | 1 | what changed since a revision, and who (ai / author) |
| `selection_get` / `selection_set` | 1 | the author's selection |
| `validate` / `validate_fix` | 2 | `ValidationFacade.Validate`; fix through `OpLevelFixRules` |
| `generator_list` / `generator_schema` / `generator_run` | 2 | scope generators through `OpRunGenerator` |
| `prefab_mode_enter` / `prefab_mode_exit` | 2 | Prefab Mode through `PrefabModeService` |
| `prefab_overrides` | 2 | a placement's overrides (read) |
| `resource_import` | 2 | copy a file from disk into the level (own history step) |
| `raw_get` / `raw_set` | 2 | the Raw tree (unvalidated; result carries a validation delta) |
| `command_list` / `command_run` | 2 | whitelisted `EditorCommandRegistry` commands |
| `cursor_resolve` | 3 | AI cursor: world rect, effective layer, resolved span, plays?, at a frame |
| `view_schematic` | 3 | PNG schematic of any frame (no playhead) |
| `frame_stats` | 3 | per-frame counts and hazard coverage over a range |
| `explain` | 3 | why an object is not drawn / not clickable / not where expected |
| `view_capture` | 3 | real pixels at a frame through the shared playhead |
| `view_filmstrip` | 3 | N real frames as one labelled contact sheet |
| `shapes_atlas` | 3 | contact sheet of shapes with ids (schematic-drawn) |
| `playhead_get` / `playhead_set` | 3 | the shared playhead (set only when the author is idle) |
| `music_analyze` | 4 | analyse an audio resource; summary + confidence + notes |
| `music_table` | 4 | per-bar/beat rows: energy L/M/H, onsets, strongest hit |
| `music_strip` | 4 | PNG: band energy + beat/bar grid + markers + hazard starts |
| `music_resolve` | 4 | time address <-> frame and bar.beat |
| `music_check` | 4 | objects/keys off the beat grid beyond a tolerance |
| `music_play` | 4 | play a range for the AUTHOR to listen to (takes the playhead) |
| `beatgrid_propose` / `beatgrid_apply` | 4 | analysis -> `BeatSegment`s through `OpLevelBeat*` |
| `context_list` / `context_read` / `context_write` | 5 | the level's `ai/` files |
| `guide` | 5 | topic pages rendered from DocsPublic |

### `edit_batch`

```
edit_batch {
  expectedRevision: 41,
  caption: "Chorus 1: ring bursts on every downbeat",
  ops: [ { "op": "create", "ref": "$a", ... }, { "op": "key", "id": "$a", ... }, ... ]
}                                                      // at most AgentRules.MaxBatchOps = 512 ops
-> { revision: 42, created: { "$a": 118 }, warnings: [...], hints: [...] }
```

**The batch is ONE `OpAgentBatch` operation** (`GameEditor/Agent/OpAgentBatch.cs`, a
`LevelEditorOperation, ICompositeOperation`) executed through `LevelEditor.Execute`:

- It is `Init`ed with the caption, the `OperationPool`, and a list of `IAgentStep` (one per ATOMIC
  verb, pure data parsed by the runner; the runner splits a `create` with optional fields into a create
  step plus one step per field on its `$ref` - see the verb table). Nothing is rented before `Redo`.
  Its own `TargetScope`/`TargetCounter` are pinned by `EditorExtensions.PinScope` at `Execute` time
  like any operation; since its children do not exist yet then, **`OpAgentBatch` copies its own
  `TargetScope`/`TargetCounter` onto every child before that child's `Redo`.**
- **First `Redo`:** for each step in order: resolve `$refs` from ids created by earlier steps (a
  create step records its child's `CreatedObjectId` after that child's `Redo`); VALIDATE against the
  live state as earlier steps left it (target exists and has the verb's object type; a key exists /
  does not exist at the local frame as the verb needs; `HierarchyMath.WouldExceedDepth`; the remaining
  creates fit `ObjectIdBudget` - read whether it reserves or only checks before relying on it; values
  in range); rent and `Init` the step's child operation(s) (`TryPrepare`), pin scope, `Redo` each,
  append each to `Children` only after its `Redo` returned; a child that reports `WasRefused` is a
  validation failure. On the first failure: `Undo` every child in `Children`, in reverse; release
  them AND every child the failing step rented but never ran; **clear `Children`** (else
  `OperationPool.Release(batch)` releases them a second time); set `WasRefused` with `FailureIndex`
  and `FailureReason`. `LevelEditor.Execute` then retracts the node and returns `false` (the
  `OPERATION_SAFETY_PLAN` contract); the handler answers `refused` with index and reason. A child that
  THROWS gets the same rollback, then the exception is rethrown and the handler answers `internal`.
- **Later `Redo`/`Undo`** (author's Ctrl+Y/Ctrl+Z): replay `Children` like `OpGroup` (forward /
  reverse). `CreateObjectOperation` reuses its cached object and id on a later `Redo` (~125-128) and
  keyframe ops look up by id, so the replay is exact.
- `OperationNameKey` = `op_group_ai-batch`; `OperationCaption` = the caption (shown in History). It is
  always a composite, even with one step, so the caption is never lost.
- `Reset` only clears `Children`, steps, caption and failure state; it releases nothing
  (`OperationPool.Release` has already returned the children through `ICompositeOperation`).
- In Prefab Mode the handler answers `prefab_mode` (decision 12) until Phase 2.

**Verbs** (Phase 1; every frame given by the AI is GLOBAL and converted with
`FrameSpan.ToLocalFrame` of the owning object's span where the operation wants a local one):

| Verb | Fields | Child operations |
|---|---|---|
| `create` | `type` (`rect`/`shape`/`text`/`effect`), `ref`, `parent`, `start`, then optional `name`, `layer`, `duration`, `shape` | `OpLevelCreate<Type>Object.Init(start, parent)` (as `EditorView.OnAddShape`). The RUNNER (not the step) turns each optional field into a separate following step on the same `$ref` (`name`, `layer`, `span` with the given start + duration, `shape`), because a step can only `Init` operations whose target id already exists. The create's own default span/layer are therefore replaced only when asked |
| `delete` | `ids` | for each id, its subtree (`ObjectSubtreeUtils.CollectIds`, deepest last, as `DeleteSelectionService`) -> `OpLevelDeleteObject.Init(id)` |
| `name` | `id`, `value` | `OpLevelObjectName.Init(id, string)` |
| `parent` | `id`, `parent` | `OpLevelObjectParent.Init(id, parent)` - keeps the global layer |
| `layer` | `id`, `value` (EFFECTIVE) | `OpLevelObjectLayer.Init(id, value - LayerMath.GetGlobalLayer(parentId, scope))`. Put `layer` after `parent` in a batch; the runner warns when a `parent` follows a `layer` on the same id |
| `span` | `id`, `start`, `duration`, `anchorStart`, `anchorEnd` | `OpLevelObjectSpan.Init(id, FrameSpan)` |
| `active` | `id`, `value` | `OpLevelObjectActive.Init(id, bool)` |
| `shape` | `id`, `shape`, `shader` | `OpLevelObjectShapeId.Init(id, ShapeId)`, `OpLevelObjectShaderType.Init(id, ShaderType)` (shape objects only) |
| `text` | `id`, `value` | `OpLevelObjectText.Init(id, IString)` (text objects only; a plain string becomes the SDK's single-language `IString`) |
| `key` | `id`, `track`, `frame`, `value`, `ease` | `KeyOperationTypes.GetStructural/GetValue(track, obj)` return a `Type`: no key at the local frame -> `((IKeyframeOperation)pool.Get(structuralType)).InitAdd(id, local)` THEN `((IKeyframeValueOperation)pool.Get(valueType)).Init(id, local, (IKeyframe)wholeKeyframe)`; a key there -> the value op alone. Both are children of the SAME step, run in that order |
| `unkey` | `id`, `track`, `frame` | structural `.InitRemove(id, local)`; validation requires the key to exist |
| `meta` | `field` (`name`/`description`/`tags`/`authors`), `value` | `OpMeta*` |

`track` is one of `position`, `rotation`, `scale`, `size`, `anchorMin`, `anchorMax`, `pivot`,
`color`, `uv`, `textFontSize`, `textAppearing`, `textFillment` (the `KeyTrack` members; `color`
resolves by object type). Audio-track keys (`volume`, `stereoPan`, keyed by `AudioId`) arrive with
audio tracks in Phase 2. Values use the readable value codec.

The AI flag (decision 10) is a step the runner appends itself (`OpMetaLevelAiGenerated`) when the
level's flag is not already `Yes`.

**Warnings** (in the result, never failures): an input clamped to its `Rules` range (each verb clamps
with the SDK constant that owns the range and reports old -> new); a created drawable object with no
size keyframe (`defaults.size` is zero); a child span reaching outside its parent's (legal - it just
does not play there); two objects sharing an effective layer AND a start frame that carry random
values (identical rolls by design); a `parent` after a `layer` on the same id.

### The readable value codec (`BH.SDK.Agent.AgentValueCodec`, pure)

Polymorphic values are written on disk as `[typeEnum, payload]`; the codec maps them to
`{ "kind": "Vector2Rect", "minX": 0, "minY": 0, "maxX": 1, "maxY": 2 }` and back **by reflection**:
- implementations found by scanning `typeof(IFloat).Assembly.GetTypes()` for non-abstract classes
  assignable to each family interface (the families listed in Facts, including `IColor4X4Key` and the
  effect families);
- `kind` = the class name; members = public get/set properties carrying `[JsonProperty]`, named by C#
  name in camelCase;
- RECURSIVE: a member that is itself a family interface, a list of models, or a nested model is
  encoded the same way;
- `Keyframe.Frame` is never emitted raw: keyframe reads go through `keys_get`, which converts it to a
  global frame, and the codec skips it;
- colours: `"#RRGGBBAA"` for `IColor4` (`Color4Value`), `"#RRGGBB"` for `IColor3`, `{ "theme": n }`
  for `Color4ThemeRef`/`Color3ThemeRef` by family (`n` in `ValueRules.Min/MaxThemeIndex`, a slot of the
  active theme).
A test enumerates every implementation of every family and round-trips a populated instance, so a new
SDK value type is covered the day it is added.

## Context for the AI

### Server instructions (always loaded, under 2000 characters)

Clients truncate long instructions (observed: another server's instructions arrived cut). The text,
in `Mcp~/ServerInstructions.cs`, verbatim:

```
You are editing a Bullet Hero level in the running game's level editor while its author watches.
1. The author has priority. On user_busy or preempted, wait and retry later; never fight the author.
2. Write only with edit_batch, passing expectedRevision from your last read. On stale, re-read first.
   One batch is one undo step for the author: batch one coherent change and caption it.
3. Positions are world units. Time is global frames counting from 1, or "s:12.5", or bar/beat
   addresses once the level has a beat grid. The game converts to what the file stores.
4. Read small: level_outline and object_query page and filter. Never ask for everything.
5. Look before and after: view_schematic for any frame (cheap, does not move the playhead);
   view_capture / view_filmstrip for the real look (moves the author's playhead, only when idle).
6. You cannot hear. Use music_analyze, music_table, music_strip, and ask the author to listen
   (music_play) when timing matters. Trust the level's beat grid over your own estimate.
7. Read the level's context first (context_read). When you learn something a future session needs -
   the brief, the author's remarks, decisions, the section plan - record it with context_write.
8. Publishing, deleting levels or files, and writing over another level are not available to you.
Call guide with topic "index" for: coordinates, time, randomness, prefabs, shapes, avatar,
generators, design.
```

Tools a phase has not delivered yet are simply absent; the text stays as is.

### `guide(topic)` - rendered from DocsPublic, never a third copy

- Topics map to EXISTING public pages (en), listed in `BH.SDK.Agent.AgentGuideManifest`
  (topic -> DocsPublic relative paths). One new public page is written for MCP itself (Phase 6).
- Rendering happens in the UNITY EDITOR (Phase 5): `{{ui:key}}` from `DocsPublic/game/en.yaml` through
  `StringsSync.ReadFile` (`Services/Editor/Localization/`); `{{v:key}}` from `DocsPublic/values.yaml`
  through a new small flat reader (`key: value`, quoted string or bare number, printed exactly as
  written - the localization parser rejects dotted keys and bare numbers); wiki links to plain titles;
  frontmatter stripped. Output: `Assets/StreamingAssets/mcp-guide/<topic>.md` (gitignored). The game
  serves it over the bridge (`guide.get`); the server holds no docs.

### Hints inside results (just-in-time context)

Each hint is a short sentence attached to the result that triggered it, keyed (`AgentHintKey`); the
server drops a hint it already sent within `AgentRules.HintRepeatAfterCalls` = 50 calls. Phase 1 set:
`zero-size-group`, `span-outside-parent`, `same-layer-same-start-random`, `local-keyframes`,
`effective-layer`, `stale-read`, `prefab-mode`.

### The level's `ai/` folder (Phase 5)

```
<level>/ai/manifest.json   { "format": 1, "share": true }   created with the first AI file
<level>/ai/CONTEXT.md      brief, music, sections, decisions, author remarks, open questions
<level>/ai/<name>.md|.json   further AI files, same rules
```

- Created only by `context_write`; nothing creates an empty folder or file.
- Text only (`.md`, `.json`), each file at most `AgentRules.MaxContextFileBytes` = 256 KiB, the folder
  at most `AgentRules.MaxContextFolderBytes` = 1 MiB, names `[a-z0-9-_.]` without a path separator.
- `share: false` (the author's opt-out) keeps the folder out of every archive and Workshop upload; the
  protected export modes never pack it (decision 11).

### MCP prompts (Phase 5)

`build_level_from_music`, `review_section`, `continue_level` - short workflow texts (read context ->
analyse music -> propose sections -> skeleton -> fill -> look -> ask the author).

## Settings - `local.json` section `mcp` (`AgentLocalSettings`, Services.Shared)

| Field | Default | Meaning |
|---|---|---|
| `Enabled` | `false` | the bridge listens at all |
| `Port` | `0` | fixed port, 0 = ephemeral |
| `PlayheadAfterCapture` | `Return` | `Return` / `FollowAi` (Phase 3) |
| `RevealAiEdits` | `false` | select + ping what an AI batch created/changed (Phase 3) |
| `MaxImageSide` | `768` | largest side of any image returned (Phase 3) |

UI: `Services/Root/ViewsUnmanaged/McpSettingsView.cs`, registered with `RegisterViewUnmanaged` in
`RootScope` exactly like `CacheCleanupView` and adopted by `SettingsView` into a new foldout
(`foldout1 settings-section`) in the Game Editor tab, hidden when `Application.isMobilePlatform`. It
binds to `LocalSettingsService`, not to `SettingsValues`; the tab's Reset does not touch it.

## Phases

### Phase 0 - spikes

Each spike ends with a `> **Spike result**` line here. A failed spike stops the plan.

**S1 - loopback TCP in a player.** In a throwaway Development build (Windows IL2CPP), a `TcpListener`
on `127.0.0.1:0` on a background thread accepts a connection from a PowerShell
`System.Net.Sockets.TcpClient`, echoes one line, and the main thread observes it through a
`ConcurrentQueue`. Repeat in the Editor (Mono). Pass: both echo; quitting closes the socket with no
exception in `Player.log`. Do not commit the spike code.

> **Spike result (2026-10-11):** PASSED, both halves.
> - Editor (Mono): listener on `127.0.0.1:0` on a background thread, a PowerShell `TcpClient` in a
>   separate process sent a line and got the echo; the main thread drained the `ConcurrentQueue`
>   (managed thread id 1).
> - Player: `WIN_FREE_Debug` profile, Development, IL2CPP, built in 466 s through `manage_build`.
>   Echo from a PowerShell client; the queue drained on main thread 1; a `quit` line ->
>   `Application.Quit()` -> exit code 0. `TcpListener.Stop()` makes the blocked `AcceptTcpClient`
>   throw `SocketException` (`Interrupted`): EXPECTED, the bridge must catch it while stopping and
>   treat it as a clean shutdown. No other exception from the spike in `Player.log`.
> - Side effects worth knowing: building a non-active profile through `manage_build` left the Editor
>   switched to that profile afterwards (switched back by hand), and the player carried the ACTIVE
>   platform's Addressables (`aa\Android`), so it booted with broken content - irrelevant to a socket
>   test, relevant to Phase 6 if a build is ever scripted the same way.

**S2 - the MCP server shape.**

> **Spike result (2026-10-10, run in a scratch folder outside the repo):** PASSED for the protocol;
> the real-client half is open.
> - `ModelContextProtocol` **2.2.0** + `Microsoft.Extensions.Hosting` 10.0.12 build on **net8** with
>   the Unity-bundled SDK 8.0.318. Driven over stdio by a script speaking MCP `2025-06-18`:
>   `initialize` returns the server `instructions`; `tools/list`; a text tool; an image tool via
>   `ImageContentBlock.FromBytes(bytes, "image/png")` (in 2.x `Data` is base64 UTF-8 bytes, not a
>   string); a tool round-tripping a `UserSettings` envelope through the SDK's `SerializationService`
>   (identical bytes both ways). Startup ~0.5 s.
> - **Trimming:** `WithToolsFromAssembly()` returns NO tools in a trimmed binary (IL2026). Register
>   explicitly with `WithTools<T>()`, which needs NON-static tool classes (static methods inside are
>   fine). With that, `-p:PublishTrimmed=true -p:TrimMode=partial` works, SDK serialization included.
> - Self-contained single-file sizes: win-x64 **22.0 MB** (untrimmed 70.8 MB), linux-x64 31.7 MB,
>   osx-arm64 31.0 MB; cross-publishing linux/osx from Windows works.
> - Logging: `AddConsole(o => o.LogToStandardErrorThreshold = LogLevel.Trace)` keeps stdout clean.
> - **Open:** registering the binary in a real MCP client (Claude Code / another) and seeing the image
>   rendered. The author does this in Phase 1's manual verification.

**S3 - one still through the shared playhead.** In the Editor (Play mode, a level open), from a
temporary `[ContextMenu]` on a temporary MonoBehaviour: save `PlayData`, `PlayerService.SeekFrame(f)`,
`SetExporting(true)`, `VideoFrameCapture.Begin(main, 768, 432, postProcessing: true)`, render 2 frames,
read back, `Texture2D.LoadRawTextureData` + `EncodeToPNG`, restore as `VideoExportSession.Dispose`
does. Pass: the PNG matches the editor at that frame with overlays hidden; the playhead returns; wall
time recorded (target under 300 ms); note how many frames an effect needs after `ForceUpdate` to look
settled. Delete the temporary code.

> **Spike result (2026-10-11):** PASSED. Run from a coroutine started by `execute_code` on the
> `EditorScope` object (no temporary file, so no domain reload in Play mode); level `3a3c260c-...`
> ("New zero demo") opened through an in-memory `LaunchArgsScriptable` override, frame 1800.
> - Wall time from `SeekFrame` to the encoded PNG of the second render: **66 ms** (768x432, post on).
> - **The first render after `SeekFrame` shows the OLD moment** (frame 2670, where the playhead was):
>   `Apply` from Update runs before the player has rebuilt `LevelFrameState` for the new frame. From
>   the second render on the picture is stable (byte diff 0 across renders 1-7). So
>   `AgentRules.EffectSettleFrames` = 2 (render twice, keep the second); it is not over 2.
>   Scope: whether an effect was visible at that frame was not checked.
> - Content matches the editor at that frame (same objects, same positions); the framing is the
>   LEVEL camera (`CameraTransform`), as in Video Export, not the author's free editor camera. Not
>   flipped. Overlays hidden by `SetExporting(true)`.
> - Restore: `PlayData` saved and written back + `ForceUpdate`; the playhead returned (the level was
>   playing, so it resumed from there).

**S4 - PCM.** In the Editor, time `AudioClip.GetData` + mono downmix of the level's 3-minute track and
record the memory delta. Pass: completes; float count = `samples * channels`.

> **Spike result (2026-10-11):** PASSED. The level's track (`Dunderpatrullen - 10 - 1up Muncher.ogg`,
> 270.3 s, 44100 Hz, stereo, `DecompressOnLoad`) loaded through `UnityWebRequestMultimedia`:
> `GetData` of 11 919 936 samples = 23 839 872 floats (= samples * channels) in **19 ms**; with a
> naive mono downmix **209 ms** (code compiled by `execute_code`, not Burst). Managed delta
> **136 MiB** = the interleaved array (91 MiB) + mono (45 MiB). `AudioAnalysisService` should read
> through `GetData(buffer, offset)` in chunks and downmix as it goes, holding only the mono array.

### Phase 1 - foundation

> **Progress (2026-10-11):** steps 1-17 landed (executed in seven chunks). Automated verification:
> `BH.SDK.Tests` 1938/1938 (`dotnet test`, minus `5_extreme`), `BH.SDK.Mcp.Tests` 40/40, Unity EditMode
> Pinpoint assemblies (`GameEditor.Tests`, `Services.GameEditor.Tests`, `Services.Shared.Tests`,
> `Services.Root.Tests`, `Core.Tests`, `BH.SDK.Tests`) 5594/5594. Live smoke in Play mode (editor
> opened on a level, bridge enabled through `AgentBridgeService.Apply`, the published `bh-mcp.exe`
> driven over stdio by a script): `EditorScope` builds, `endpoint.json` appears and is deleted on
> disable; `session_status`, `level_outline` answer; one `edit_batch` creating three keyed shapes is
> ONE History node `op_group_ai-batch "MCP smoke: three shapes"`; resending the old revision answers
> `stale`; `history_undo` removes all three. Still open for the author: a real MCP client (S2's open
> half), the settings section by eye, `user_busy` while dragging the playhead. Where the code forced
> a different shape:
> - **SDK.** `AgentRules.EffectSettleFrames` = 2 (S3). `TimeAddress` also rejects frames above
>   `FrameRules.MaxFrame`, non-integer numbers, and accepts a bare numeric string as a frame.
>   `AgentValueCodec` carries colours as 8-bit, so a colour off the 1/255 grid does not round-trip
>   exactly; it also handles `ShapeId`, enums by name and `List<T>`. DTOs carry explicit camelCase
>   `[JsonProperty]`; list tools share `AgentPagedResult` (total, offset, one line per item).
> - **Publish.** `-p:PublishTrimmed=true` on the command line reaches the netstandard SDK through the
>   ProjectReference and fails (NETSDK1124), so `BH.SDK.Mcp.csproj` sets `SelfContained`/
>   `PublishSingleFile`/`PublishTrimmed`/`TrimMode=partial` itself whenever `-r` is given; the command
>   is `dotnet publish Mcp~/BH.SDK.Mcp.csproj -c Release -r <rid> -o <dir>` (Phase 6 step 2 must drop
>   its `-p:` flags). A trimmed binary has no reflection JSON: it crashed at start on an `int[]` tool
>   parameter until `Mcp~/ToolJsonContext.cs` (source-generated, every tool parameter type listed) was
>   passed to every `WithTools<T>`. win-x64 is **30.2 MB**, not S2's 22 MB (S2 had no SDK/Newtonsoft
>   in its tools) - see Open risks.
> - **Transport.** `TcpListener.Stop()` throws `SocketException(Interrupted)` in the accept loop -
>   treated as a clean stop. `AgentBridgeService.Apply(settings)` writes `local.json` and restarts
>   (`LocalSettingsService` has no change event; `McpSettingsView` is its only caller). `hello` is
>   answered by the bridge itself; `AgentHandlerRegistry` is last-wins and disposing a registration
>   restores the previous handler (the editor's `session.status` overrides the root one).
> - **Tests without Newtonsoft.** `Core.Tests`, `Services.Shared.Tests` and `Services.GameEditor.Tests`
>   do not reference Newtonsoft (adding it is an AssemblyBuilder edit, left to the author). So the
>   `TimeAddress` parity test lives in `Services.Shared.Tests` and calls the string overloads by
>   reflection; `AgentBatchParser.ParseJson(string)`, `AgentBatchRunner.RunJson(string)` and
>   `AgentLevelReader.CallJson(method, json)` exist as string entries for tests; `AgentHandlerRegistry`
>   has no direct test.
> - **Activity.** Timelines wire through `PlayheadScrubTracker.Bind(view, arrow)` (sets
>   `TimeArrowDrawer.DraggingChanged`, a property); `HorizontalAreaScrubEnded` is keyed to the pointer
>   that started the ruler scrub. The change log names an undo with caption `"undo"`;
>   `ChangesSince` also returns `truncated` (a level open resets the log).
> - **Batch.** `IAgentStep` gained `Verb` and `Applied(ctx, children)` (a create registers its `$ref`
>   after its child's Redo). The failure is read from the caller-owned `AgentStepContext`, because
>   `Execute` releases a refused batch and `Reset` clears it; `FailureIndex` is a STEP index the runner
>   maps back to the request's op index. A refused batch still consumes object ids, so test (b)
>   restores the counter before comparing. Step tests run over a prefab scope (a real `LevelState`
>   needs the game's registries). A `span`/`duration` number without an anchor flag unanchors that edge.
>   Key payload values are not clamped (verb inputs are).
> - **Reads.** `level.open` refuses in `EditorLevelsView`'s order: `busy`, `newer_generation`,
>   `forbidden`, `unsaved_changes`, `protected`. `level.open`/`level.create`/`history.undo`/`redo`
>   also answer `prefab_mode`; `level.save` is allowed there. `level.create` refuses when dirty and
>   answers `invalid_params` for an out-of-range framerate/duration. `level.list` rescans every call
>   (the browser's cache is empty until it is opened). `object.get` is assembled by hand (`FrameSpan` is
>   not a codec value; `PrefabObject.ObjectIds`/`Modifications` are not shown). Outline `shape:` prints
>   the catalog name (`Circle_S2_T8`) and adds `[inactive]`/`[not playing]`.
> - **Server.** Hint repeat suppression is done here, not in Phase 5. `edit_batch` `ops` is a
>   `JsonElement` with an untyped schema.
> - **Settings.** The foldout itself is the view root (`mcp-settings-panel`), last in the Game Editor
>   tab; port 0 or 1024-65535, anything else reverts.
> - **Strings** (en, ru, zh): `op_group_ai-batch`, `settings_game-editor_mcp_title`,
>   `settings_game-editor_mcp-enabled`, `settings_game-editor_mcp-port`,
>   `settings_game-editor_mcp-copy-config`, `settings_game-editor_mcp-state-off`,
>   `settings_game-editor_mcp-state-listening`, `settings_game-editor_mcp-state-connected`,
>   `hint_settings_game-editor-mcp-enabled`, `hint_settings_game-editor-mcp-port`.
> - **Spikes, side notes.** Building a non-active profile through `manage_build` switched the Editor's
>   active profile and packed the active platform's Addressables (S1).

**Depends on:** `OPERATION_SAFETY_PLAN` completed; S1 passed.

**Files created**

SDK (`Assets/Plugins/BH.SDK/`):
- `Agent/AgentProtocol.cs`, `Agent/AgentErrorCode.cs`, `Agent/AgentRules.cs` (`DefaultPageSize`,
  `MaxPageSize`, `MaxBatchOps`, `HintRepeatAfterCalls`, `MaxContextFileBytes`,
  `MaxContextFolderBytes`, `ChangeLogCapacity` = 256, `CallTimeoutSeconds` = 60,
  `CaptureTimeoutSeconds` = 20).
- `Agent/Messages/*.cs` - request/result DTOs per method (plain Newtonsoft classes, NOT
  `[GenerateModel]`: they never reach a level file).
- `Agent/AgentValueCodec.cs`, `Agent/TimeAddress.cs`, `Agent/AgentEndpoint.cs` (endpoint file shape +
  `DefaultPath(os)` from company `vertoker`, product `Bullet Hero`), `Agent/AgentHintKey.cs`.
- `Agent/CLAUDE.md` (the `new-claude-md` skill) + a row in `BH.SDK/CLAUDE.md`'s folder index.
- `Models/FileNames.cs` - `AgentDirectory`, `AgentEndpointFile`.
- `BH.SDK.csproj` - add `Mcp~\**\*.cs` to the `Compile` `Exclude`.
- `Mcp~/BH.SDK.Mcp.csproj`: net8 Exe, `AssemblyName` `bh-mcp`, `Nullable`/`ImplicitUsings` disabled
  like ConsoleSmoke, `<Compile Remove="Tests\**" />`, `ProjectReference ..\BH.SDK.csproj`, NuGet
  `ModelContextProtocol` 2.2.0 and `Microsoft.Extensions.Hosting` 10.0.12 (the S2 versions).
- `Mcp~/Program.cs` - host; stdio transport; `WithTools<...>()` listing every tool class explicitly;
  `--endpoint` argument (default `AgentEndpoint.DefaultPath`); logging to stderr only.
- `Mcp~/BridgeClient.cs` - lazy connect per call, handshake, reconnect once on failure,
  `not_connected` telling the AI to ask the author to open the game and enable MCP.
- `Mcp~/Tools/*.cs` - one NON-static `[McpServerToolType]` class per area; each method a thin
  forwarder with a `[Description]` written for the AI (what, units, cost).
- `Mcp~/ServerInstructions.cs`, `Mcp~/README.md` (dev publish command, client config shape).
- `Mcp~/Tests/BH.SDK.Mcp.Tests.csproj` (net8 NUnit) + `Metadata.cs` (copied from `BH.SDK/Tests`,
  namespace changed) + a `FakeBridge` (in-process `TcpListener`).

Game:
- `Services/Shared/Agent/AgentBridgeService.cs` - listener thread, `AgentLineFramer` (pure, separate
  file), handshake, queue; `IStartable`/`ITickable`/`IDisposable`; starts only when
  `AgentLocalSettings.Enabled && !Application.isMobilePlatform`; restarts when the settings change;
  writes/deletes the endpoint file; one client at a time (a second connection gets `busy` and is
  closed). Exposes `State` (`Off`/`Listening`/`Connected`) as an `IObservable`.
- `Services/Shared/Agent/AgentHandlerRegistry.cs` - `IDisposable Register(string method,
  Func<JToken, CancellationToken, UniTask<JToken>> handler)`.
- `Services/Shared/Agent/AgentLocalSettings.cs`, `Services/Shared/Agent/CLAUDE.md` + index row in
  `Services/Shared/CLAUDE.md`.
- `Services/Root/...` - registration of the two services in `RootScope`; a root handler for
  `session.status` answering the screen when no editor is open.
- `Services/Root/ViewsUnmanaged/McpSettingsView.cs` + its foldout in
  `UI Toolkit/UXML/Root/SettingsScreen.uxml` + adoption in `SettingsView`.
- `GameEditor/Agent/OpAgentBatch.cs`, `GameEditor/Agent/IAgentStep.cs` (`bool TryPrepare(
  AgentStepContext ctx, Level level, LevelMeta meta, ref LevelState state, List<LevelEditorOperation>
  children, out string error)` - validates against the live state and rents + `Init`s the child
  operation(s); `OpAgentBatch` runs them), `GameEditor/Agent/AgentStepContext.cs` (scope, pool, ref
  table, warnings, local-frame helpers), `GameEditor/Agent/CLAUDE.md` + index row.
- `Services/GameEditor/Agent/Steps/*.cs` - one `IAgentStep` implementation per verb.
- `Services/GameEditor/Agent/EditorAgentSession.cs`, `EditorAgentHandlers.cs`
  (`IStartable`/`IDisposable`: registers on scope start, disposes on scope end),
  `AgentBatchRunner.cs` (parse -> steps -> `OpAgentBatch` -> `Execute` -> result),
  `UserActivityMonitor.cs`, `PlayheadScrubTracker.cs`, `Read/*.cs`, `CLAUDE.md` + index row in
  `Services/GameEditor/CLAUDE.md`. Registered in `EditorScope.cs`.

**Files modified**
- `GameEditor/Base/LevelEditorOperation.cs` - `public virtual string OperationCaption => null;`.
- `GameEditor/Services/OperationNode.cs` - `public string Caption`; cleared in `Reset`.
- `GameEditor/Services/OperationGraph.cs` - copy `operation.OperationCaption` into `node.Caption`
  next to `NameKey` in `Add`; clear it where `NameKey` is cleared (~line 385).
- `ViewsUnmanaged/LevelHistoryView.cs` - `ResolveName` appends `": " + Caption` when set.
- `Timelines/Drawers/TimeArrowDrawer.cs` - an optional `Action<bool> DraggingChanged` fired where
  `_dragging` flips (true ~192; false on PointerUp ~219 and CaptureOut ~227) and, if `_dragging` is
  still true, from `Dispose` (~105) with `false`, so a timeline torn down mid-drag cannot leak a
  `Begin`. All five views (`Audio/Beat/Events/Level/LocalTimelineView`) construct it as
  `new TimeArrowDrawer(settings.Timeline.TimeArrow, FrameRules.MinFrame)` and are DI-constructed
  (`EditorScope` ~269-276): each injects `PlayheadScrubTracker` (`Begin`/`End`, a counter) and passes
  the callback.
- `Timelines/BaseTimelineView.cs` - a `HorizontalAreaScrubEnded` observable raised in `OnUp` (~417)
  and on capture-out when the gesture started in the horizontal area; `HorizontalAreaScrubbed` fires
  on down and every move only and has no end of its own. The five views feed both into the tracker
  (`Begin` on the first scrub event of a gesture, `End` on the ended event).
- `ViewsUnmanaged/EditorInputCameraView.cs` - `public bool AnyPointerDown => _entries.Count > 0;`.
- Strings (the `localization-sync` skill; en, ru, zh in `DocsPublic/game/*.yaml`): first read the Grid
  foldout's keys in `DocsPublic/game/en.yaml` and `SettingsScreen.uxml` and copy THAT pattern exactly
  (title `settings_game-editor_<section>_title`; labels, tooltips and the per-field
  `HintTooltipButton` `hint_settings_game-editor-<field>` with class `hint-btn--field`). Keys:
  `op_group_ai-batch`; section `mcp` title; fields `mcp-enabled`, `mcp-port`; state texts
  `mcp-state-off`, `mcp-state-listening`, `mcp-state-connected`; button `mcp-copy-config`; hints for
  the two fields. Record the final key list in the progress note.
- `.claude/rules/dependencies.md` - an entry: NuGet packages of `BH.SDK/Mcp~` (net8, never Unity,
  never `packages.config`); `ModelContextProtocol` + `Microsoft.Extensions.Hosting` chosen by the
  author on 2026-10-10; the trim rule (`WithTools<T>`, `TrimMode=partial`).

**Steps**

1. SDK constants and DTOs (`AgentProtocol`, `AgentErrorCode`, `AgentRules`, `FileNames`, `Messages/`).
   Exclude `Mcp~` in `BH.SDK.csproj`. `dotnet build Assets/Plugins/BH.SDK/BH.SDK.csproj` succeeds.
2. `TimeAddress` (frame and seconds forms) + tests: `120`, `"f:120"`, `"s:0"` -> 1, `"s:2"` at 60 fps
   -> 121, duration `"s:2"` at 60 fps -> 120, `"s:-1"` and `"f:0"` -> parse error naming the input.
3. `AgentValueCodec` + the every-implementation round-trip test + colour string forms + theme refs +
   a nested case (`Color4X4Key` with four `IColor4`s) + `Keyframe.Frame` skipped.
4. `AgentEndpoint` read/write + `DefaultPath` per OS + tests (temp directory).
5. Game transport: `AgentLocalSettings`, `AgentLineFramer`, `AgentBridgeService`,
   `AgentHandlerRegistry`, root registration, `session.status`. Test in `Services.Shared.Tests`: the
   framer joins split lines and splits joined ones across partial reads, and rejects a line over
   `MaxMessageBytes`.
6. Server skeleton: `Program`, `BridgeClient`, `ServerInstructions`, `session_status`. Tests against
   `FakeBridge`: handshake ok; `bad_token`; `protocol_mismatch`; `not_connected` with no endpoint file.
7. `PlayheadScrubTracker` + the `TimeArrowDrawer` callback and `BaseTimelineView.HorizontalAreaScrubEnded`
   wired in all five timeline views (test the tracker: nested Begin/End, End without Begin ignored);
   `EditorInputCameraView.AnyPointerDown`; `UserActivityMonitor` + `Interrupted`.
8. `EditorAgentSession`: revision on `OperationBuffer.BufferUpdated` and `EditorService.LevelOpened`;
   sessionId; change log ring `{ revision, source, nameKey, caption }` (`source` = `ai` for the batch
   the runner itself just executed, else `author`).
9. Caption plumbing (`OperationCaption`, `OperationNode.Caption`, `OperationGraph.Add`,
   `LevelHistoryView`). Test in `GameEditor.Tests`: a recorded op with a caption puts it on its node;
   eviction/reset clears it.
10. `OpAgentBatch` + `IAgentStep` + the verb steps. `OpAgentBatch`'s own rollback and replay are
    tested in `GameEditor.Tests` with fake steps; the cases below, which need the real verbs, go in
    `Services.GameEditor.Tests`, over a level built in code: (a) create + key on `$a` + name in one batch is ONE history node and one Undo removes
    everything, one Redo restores the same ids; (b) a batch whose 3rd step targets a missing id leaves
    the level byte-equal (serialize before/after) and the history untouched, `FailureIndex` = 2;
    (c) `key` on an existing frame edits in place, on a new frame adds; (d) `unkey` on a missing frame
    is refused; (e) `delete` of a parent removes its subtree and Undo restores it; (f) keyframe frames
    are stored LOCAL (`span.start 100`, global key 110 -> stored 11 with `MinFrame` 1); (g) `layer`
    sets the effective layer under an offset parent; (h) the AI flag step is added once.
11. `AgentBatchRunner` + `edit.batch` handler: `expectedRevision`, `user_busy` while dragging or
    scrubbing, `prefab_mode`, `locked`, mapping of failure/exception to `refused`/`internal`, warnings
    and hints. Tests in `Services.GameEditor.Tests` for `stale` and `prefab_mode`.
12. Read handlers: `level.list`, `level.outline`, `object.query`, `object.get`, `keys.get`,
    `events.get`, `resources.list`, `shapes.find`. Outline line:
    `#12 Shape "boss-ring" L5(+2) f120+60 shape:RingHalfThin kids:3` (L = effective layer, (+n) = own
    local layer when it differs, f = global start + duration). Tests: paging, effective layer, global
    key frames under an offset parent.
13. Level handlers. The handlers do NOT take the busy slot (the `EditorService` methods do): check
    `BusyGateService.IsBusy` -> `busy`, then call. `LastLoadResult` (`ProtectedLoadResult`: `Ok`,
    `NotFound`, `PassphraseRequired`, `WrongPassphrase`, `Damaged`, `Unsupported`, `Newer`) is not
    reset when the slot refuses, so read it only after a call that ran, and pair it with a `LevelOpened`
    (`IObservable<Unit>`, also fired on create) or `LevelSaved` (`IObservable<bool>`) seen DURING the
    call. `HasOpenLevel` is not a failure signal (it stays true after a failed load).
    - `level.open`: ALL refusals are decided BEFORE calling `LoadLevelAsync`, because the load
      disposes the open level first and a failed load leaves the editor with no level:
      `unsaved_changes` when `LevelDirtyService.IsDirty`; `newer_generation` when
      `info.NewerThanThisBuild` (as `EditorLevelsView` ~131); `forbidden` (hint: the author can copy
      it) when the source is not writable; `protected` when `info.LevelProtected &&
      !protection.Has(id)` (as `EditorLevelsView` ~245-248). After the call: success = `Ok` + a
      `LevelOpened` seen; anything else -> `internal` naming the result (the editor may now be empty -
      say so in the message). On success hide `EditorSettingsView` as `EditorLevelsView` does.
    - `level.create`: build the level with `EmptyLevelGenerator` explicitly (do not depend on which
      generator the Create tab has selected): `Parameters` `LevelName` (`IString`), `LevelDescription`
      (`IString`), `Framerate` (int, default 60), `FrameDuration` (a frame COUNT, default 600 - convert
      the AI's duration with the `ToFrameCount` form), `PinScreenAspect` (default true); then the rest of
      `EditorCreateLevelView.OnCreateLevel` (~433-477) minus its confirmation guard and the archive
      steps, then `CreateLevelAsync`. The `LevelId` is fresh (`new LevelMeta()`), so no collision check
      exists or is needed.
    - `level.save`: `EditorService.Save`; success = a `LevelSaved(true)` seen during the call.
14. `history.*` (undo/redo through `LevelEditor`, refused while `IsLocked`), `changes.since`,
    `selection.*`.
15. Server tools for everything above.
16. `McpSettingsView`: Enabled toggle, Port field, state label, Copy client config. The config's
    command: a build -> `<Application.dataPath>/../mcp/bh-mcp.exe` (Windows), `.../bh-mcp` (Linux),
    `<Application.dataPath>/Resources/mcp/<rid>/bh-mcp` (macOS, rid by
    `RuntimeInformation.OSArchitecture`); the Editor -> `Assets/Plugins/BH.SDK/Mcp~/bin~/publish/
    <rid>/bh-mcp(.exe)` (produced by the command in `Mcp~/README.md`). Args: `--endpoint
    <absolute endpoint path>`.
17. Strings, `dependencies.md`, the four `CLAUDE.md` files and index rows. Each folder file stays a
    summary (about 60 lines, the `new-claude-md` skill): traps and pointers only, the design itself in
    `Docs/Architecture/LEVEL_MCP.md`.

**Verification**
- `dotnet test Assets/Plugins/BH.SDK/Tests/BH.SDK.Tests.csproj --filter "TestCategory!=5_extreme"` and
  `dotnet test Assets/Plugins/BH.SDK/Mcp~/Tests/BH.SDK.Mcp.Tests.csproj` - all pass.
- Unity, Pinpoint assemblies (`Docs/TESTING.md`): `GameEditor.Tests`, `Services.GameEditor.Tests`,
  `Services.Shared.Tests` - all pass, totals reported.
- By hand (the author): publish the server (README command), enable MCP in settings, Copy client
  config into an MCP client, open a level, ask the AI for three shapes in one batch. Expected: they
  appear live; History shows ONE row "AI batch: <caption>"; one Ctrl+Z removes all three; level
  metadata shows AI-generated = Yes and the same Ctrl+Z reverts it; the AI's `view`-less tools answer;
  dragging the playhead while the AI writes makes it report `user_busy`. This also closes S2's open
  half.

### Phase 2 - authoring breadth

> **Progress (2026-10-11):** steps 1-9 landed (four chunks). Automated: `BH.SDK.Tests` 1947/1947,
> `BH.SDK.Mcp.Tests` 53/53, Unity EditMode Pinpoint assemblies (the six of Phase 1) 5666/5666; the
> trimmed win-x64 server lists 32 tools, all described (30.3 MB). Live smoke in Play mode through the
> published server: `generator_run gen_geometry_grid` = one History node (`OpRunGenerator` + the AI
> flag), undone; `prefab_overrides`; `prefab_mode_enter` -> batch lands in the template (`scope
> prefab:<guid>`), a level verb there is refused, `prefab_mode_exit`; one batch with a marker, an
> audio track + volume key and `setting seed`; `raw_get` walk + `raw_set level.settings.seed` +
> undo; `selection_set` + `command_run cmd_editor_duplicate` + undo, `cmd_editor_save` forbidden;
> `validate_list`/`validate_fix` (nothing to fix); on a throwaway level: `level_create`,
> `resource_import` (and `forbidden` on the same name), `edit_batch`, `level_save`, `level_open` back.
> Where the code forced a different shape:
> - **Names.** Method names are `area.verb` with `_` allowed in the area (`prefab_mode.enter`);
>   `validate` is `validate.list`/`validate_list`. Prefab ids are template GUID strings.
> - **Verbs.** `levelkey`/`levelunkey` (owners camera/game/player/post; markers and checkpoints are
>   `game` tracks, not verbs of their own), `audiotrack`/`audioset`/`audiodelete`/`audiokey`/
>   `audiounkey`, `setting` (framerate/duration/seed/orientation; framerate keeps frame numbers and
>   always warns), `prefab_pack`, `prefab_flatten`; placing a template is `create type:prefab`.
>   Level-wide verbs are refused inside a template, where the root is id -3. Results add
>   `createdAudio`/`createdPrefabs`. Not covered: audio effects, track split/move/span-fit.
> - **Code touched outside Agent/.** `OpLevelCreateAudioTrack.CreatedAudioId` (read-only accessor);
>   static `PrefabPackService.CanPack`/`PrefabFlattenService.CanFlatten` (the instance methods
>   delegate, one decider); `PrefabMaterializer.WouldCreateCycle` (a seeded create did not check it).
> - **Prefab Mode.** `history.undo/redo` are allowed there (as the editor's Ctrl+Z); `level.open`/
>   `level.create` still answer `prefab_mode`.
> - **Generators.** The run is a `GeneratorRunStep` inside an `OpAgentBatch` followed by the AI-flag
>   step, so decision 10 holds in one node with `OpRunGenerator` unchanged. Extra params:
>   `confirmDangerous`, `caption`. Created ids come back as runs (`"41-104"`) plus `createdCount`.
>   `end` is the first frame not covered. Batch warnings are not collected for generator output.
> - **Decision 10 is NOT met** for `resource.import` (the service executes its own operation),
>   `validate.fix` (`OpLevelFixRules` swaps level and meta wholesale) and `command.run`; `raw.set`
>   sets the flag in its own snapshot. The import says so in a warning. Author's call.
> - **Imports** land in the level folder ROOT (`LevelResourcesService.ResolveUri`), not
>   `resources/`; `forbidden` tests that path. A file that fails to load stays copied (the AI may
>   not delete files). The import's `BeginAiWrite()` spans its async load.
> - **Raw.** `raw.set` drafts its own copy and executes `OpLevelRawEdit` directly (the author's Raw
>   tab stays as it was; the flag rides in the snapshot); it also accepts whole collections in wire
>   form, which the author's Raw UI does not.
> - **Commands.** The whitelist allows `cmd_editor_duplicate` only; every other constant is excluded
>   with a reason. A command's history node is recorded as the author's (`source` keys on the node).
> - **Dirty.** Any buffer update, undo included, marks the level dirty (`LevelDirtyService`, by
>   design), so after an AI undo `level_open`/`level_create` answer `unsaved_changes` until a save.
> - **Not covered by automated tests** (the test bed has no game registries): a whole generator run,
>   level-scope `prefab_pack`/`prefab_flatten` success, `prefab_mode_enter/exit`, the import/raw/
>   command/fix handlers end to end - all exercised by the live smoke above instead, except
>   `prefab_pack`/`prefab_flatten` and `prefab_mode_exit {all}`.

**Depends on:** Phase 1 landed.

**Files**
- `BH.SDK/Generators/GeneratorSchema.cs` (pure): from `IGenerator.ParametersType` public instance
  FIELDS + `Hints` (order, sections, labels, ranges, steps, units, choices, read-only) emit a JSON
  schema; `Visible` is evaluated against `CreateDefaultParameters()` and against the caller's values
  at run time.
- `Services/GameEditor/Agent/Steps/` - steps for: level keyframes (`Op{Camera,Game,Player,Post}Key*`, owner
  `camera|game|player|post`, `LevelKeyOperationTypes`), audio tracks (`OpLevelCreateAudioTrack`,
  `OpLevelAudioTrack*`), audio keys (`AudioKeyOperationTypes`, `AudioId`), markers and checkpoints
  (`OpGameKeyMarker`, `OpGameKeyCheckpoint`), level settings (`OpLevelSettings*`), prefabs
  (`OpLevelObjectPrefabPack`, `OpLevelCreatePrefabObject`, `OpLevelObjectPrefabFlatten`).
- `Services/GameEditor/Agent/` - `GeneratorHandlers.cs`, `PrefabHandlers.cs`,
  `ResourceHandlers.cs`, `RawHandlers.cs`, `CommandHandlers.cs`, `AgentCommandWhitelist.cs`,
  `ValidateHandlers.cs`.
- `Mcp~/Tools/` - the matching tool classes.

**Steps**
1. Prefab Mode support: `prefab_mode_enter/exit` through `PrefabModeService`; `edit.batch` stops
   answering `prefab_mode` and targets `gameData.ActiveObjectScope`, every result naming `scope`.
   `prefab_overrides` reads `ModificationRecorder.TryFind`.
2. The new verb steps, each with the validation the Phase 1 steps have.
3. `GeneratorSchema` + tests: every `GeneratorRegistry.All` entry produces a schema; field order equals
   `Hints.Order`.
4. `generator_list` (scope generators only - `IScopeGenerator`), `generator_schema`, `generator_run`:
   build parameters from defaults + the AI's values, `GeneratorExternalInputsService.Fill(parameters)`
   in the order `GeneratorsView` uses (~402/446/568), `OpRunGenerator.Init(...)`, `Execute`; refused
   when `HasChanges` is false. Result: created ids. Test: a run is one history node and undoes.
5. `resource_import {path, kind}`: refuse when a file of the destination name already exists in
   `resources/` (`forbidden` - the service would silently rename `_N`); call
   `LevelResourcesService.AddTexture/AddFont/AddAudio(ResourceUriType.LevelPath, path, token)`; diff
   `Level.Resources` before/after to return the new id. It is its own history step (the service
   executes its own operation) - stated in the tool description.
6. `raw_get {path}` (the `RawPathUtils` grammar with `level`/`meta` roots) and `raw_set {path,
   value}` through `RawEditService` -> `OpLevelRawEdit`; the result carries `ValidationFacade` issues
   that are NEW compared with before the edit.
7. `AgentCommandWhitelist`: every `EditorCommandIds` constant (not the nested `Category` class) is
   listed as allowed or excluded with a reason. Excluded at least: `Save` (use `level_save`),
   `ExportVideo`, `OpenSettings`, `OpenEditorSettings`, `OpenConsole`, `DeleteSelection` (use
   `edit_batch delete`), `Paste`/`Copy`/`OpenClipboard` (clipboard is the author's), every `Toggle*`
   panel/viewport command and `Gizmo*` (the author's view). Test: a constant neither allowed nor
   excluded fails.
8. `validate` (paged issues) and `validate_fix` (`OpLevelFixRules`, one history step).
9. Server tools.

**Verification:** Pinpoint assemblies for the touched test assemblies + `dotnet test` of both SDK
projects. By hand: ask the AI to run a generator, pack three objects into a prefab and place it twice,
import a PNG from the desktop; each is one History row and undoes.

### Phase 3 - vision and presence

> **Progress (2026-10-11):** steps 1-12 landed (four chunks). Automated: `BH.SDK.Tests` 1966/1966,
> `BH.SDK.Mcp.Tests` 63/63, Unity EditMode Pinpoint assemblies (the six of Phase 1) 5787/5787,
> `BH.SDK.UnityExtensions.Tests` new cases 9/9; the trimmed win-x64 server lists 41 tools (30.3 MB).
> Live smoke in Play mode through the published server (level `3a3c260c-...`): `frame_stats` over the
> whole level (19 samples, 95 ms); `view_schematic` at 1800 (80 shapes, 64 colliders, 109 ms) matches
> `view_capture` at 1800 object for object, not flipped; `shapes_atlas` (497 shapes, inverted ones drawn
> right); `cursor_resolve` (a child's resolved span clipped by its parent: 320 -> 315); `object_explain`
> `drawn`/`outside_span`/`not_drawable`/`not_found`; `view_filmstrip` 6 frames in 268 ms, playhead
> back (Return); `preempted` when the author starts playback mid-strip, playhead left where it was;
> `FollowAi` leaves it on the captured frame, paused; `playhead_set`; `space: world` on a child of a
> rotated, scaled parent lands the pivot on the target (-5, 4 -> -4.99999952, 4); Stop -> `stopped`,
> Allow -> connects. Found: rotation keys are RADIANS (now said in `edit_batch`); the FIRST capture of
> the session came out 768x329 with black side bars (the camera aspect of the last live frame), later
> ones 768x432 - cause not established. Not smoked: the badge and `RevealAiEdits` by eye. Where the
> code forced a different shape:
> - **Names.** `explain` is `object.explain`/`object_explain` (beside `object_get`). New
>   `AgentErrorCode.Stopped`. `AgentRules`: `HazardColor`/`CameraColor` are `static readonly Pixel`,
>   plus `MinImageSide`, `MaxFrameStatsSamples`, `CoverageWidth`/`Height`, `MaxSchematicLabels`,
>   `AtlasCellSize`, `MaxFilmstripFrames`, `DefaultFilmstripFrames`.
> - **Imaging.** Colours are the SDK's existing `Pixel`. `Agent/` may use SharpZipLib (its CLAUDE.md
>   says so); the golden tests decode with BCL `DeflateStream` because `BH.SDK.Tests` cannot reference
>   SharpZipLib.
> - **Reverse shape map.** `ShapeMeshRegistry` cannot be built in `Core.Tests` (needs a live
>   Entities world), so both directions live in a nested `MeshIdMap` that is tested; a mesh registered
>   for two shapes names the first owner and passes to a remaining one.
> - **Probe reads** (`view_schematic`, `frame_stats`, `cursor_resolve`, `object_explain`) and
>   `view_capture`/`view_filmstrip` answer `prefab_mode` inside a template (the frame is the level's);
>   `shapes_atlas` and `playhead_*` work there. The schematic does not draw texts and effects (the
>   legend says so); a shape whose mesh has no reverse entry falls back to its collider shape, then a
>   unit quad.
> - **Explain** adds `not_in_frame`, `not_drawable` (rects, placements) and `no_mesh`;
>   `capacity_overflow` is checked when the object is missing from an overflowed frame and again last
>   (dropped from a pool). The decision is a pure table (`AgentExplainRules`), tested per reason.
> - **Atlas** cells carry a number, not the 36-character shape id; `lines` maps number -> id and name.
> - **World space.** `space: "world"` is position-only and literal `Vector2Value`-only; refused in a
>   template, when the child or its parent is not in the frame, or on a zero parent scale. The probe
>   build for it is fresh per batch step, never cached.
> - **Capture.** The readback is bottom-up, so rows are flipped before `PngEncoder`; alpha forced to
>   255. It does NOT take the busy slot (it writes nothing, and holding it would make
>   `UserActivityMonitor` preempt the capture itself and drop the author's Ctrl+S); instead it answers
>   `busy` while the slot is taken and preempts if the slot is taken mid-capture. Order of refusals:
>   `busy`, then `user_busy`. Timeout -> `internal`; a cancelled call restores per the setting.
> - **Presence.** `AgentBadgeView` lives in `ViewsUnmanaged/` (`RegisterViewUnmanaged` folder rule), in
>   `viewport-tools-toggle-row`; "working" holds 1.5 s after a write (a write takes one frame). Stop =
>   `AgentBridgeService.StopClients()`: drops the socket, cancels the call in flight, refuses every
>   hello with `stopped` until Allow; switching the bridge off clears it; not stored.
> - **Settings.** `PlayheadAfterCapture` is a toggle ("playhead follows the AI"; off = `Return`).
>   `RevealAiEdits` selects + pings after `edit.batch` and `generator.run`, never while the author is
>   busy, at most 512 ids. Strings: `editor_agent-badge_{allow,allow-tooltip,connected,stop,
>   stop-tooltip,stopped,working}`, `settings_game-editor_mcp-{follow-ai,reveal-edits,state-stopped}`,
>   `hint_settings_game-editor-mcp-{follow-ai,reveal-edits}`.
> - **Not covered by automated tests** (no game registries in the test bed): the probe against the
>   live frame, schematic rendering, explain's fact gathering, a world-space key on a real child, the
>   capture itself, the badge. `bar.beat` filmstrip labels wait for Phase 4.

**Depends on:** Phase 1 landed; S3 passed. If S3 measured an effect settle time over 2 frames, use the
measured count for `AgentRules.EffectSettleFrames`.

**Files**
- `BH.SDK/Agent/Imaging/PngEncoder.cs` (RGBA8; zlib through SharpZipLib's `DeflaterOutputStream`,
  CRC32 from `ICSharpCode.SharpZipLib.Checksum`), `Raster.cs` (RGBA byte buffer; triangle fill, line,
  rect, alpha blend; plain `float` coordinates, no Unity types), `PixelFont.cs` (5x7: digits, A-Z,
  `#`, `-`, `.`, `:`, `+`), `ContactSheet.cs` (grid of images, a label under each).
- `BH.SDK/UnityExtensions/Transforms/RectTransform2DMath.cs` -
  `WorldToLocal(in RectTransform2D parentGlobal, float2 anchorMin, float2 anchorMax, float2 pivot,
  float2 worldPivotPoint)`; tests in `BH.SDK/UnityExtensions/Tests/`.
- `Core/Services/Registries/ShapeMeshRegistry.cs` - `TryGetShapeId(int meshId, out ShapeId)`.
- `Services/GameEditor/Agent/AgentFrameProbe.cs`, `SchematicRenderer.cs`, `ExplainService.cs`,
  `AgentCaptureService.cs`, `ShapesAtlas.cs`, `Vision/*Handlers.cs`.
- Presence: `Services/GameEditor/Views/...` toolbar badge (an `AgentBadgeView` registered in
  `EditorScope`; its `.uxml` element and `.uss` follow `.claude/rules/ui-toolkit.md`), strings for the
  badge and the two new MCP settings.

**Steps**
1. Imaging + golden tests (a 4x4 PNG's exact bytes; a filled triangle's pixel count; a label's
   pixels).
2. `AgentFrameProbe`: lazy allocation like `WarmBake` ~142-144, kept for the editor session, disposed
   with the scope; full `Build` at the requested frame; growth like `WarmBake` ~446-448 and one rebuild
   on overflow; invalidated on every revision change. Test: at the playhead's own frame the probe's
   `GlobalTransforms` equal the live `LevelPlayer.LevelFrameState`'s for a test level.
3. `TryGetShapeId` reverse map + test.
4. `view_schematic {frame, region?, size?, labels?}`: background colour; each visible shape in
   `ShapeSpace` filled from its triangles (`levelState.CompositeShapes.CompositeShapes` via the reverse
   map, transformed by `ShapeMatrices`) with the mean of its corner colours at 50% alpha; colliders
   outlined in `AgentRules.HazardColor`; `#id` labels at rect centres; the camera rect outlined. PNG
   (side <= `MaxImageSide`) + a legend line.
5. `frame_stats {from, to, step}`: per sampled frame - active objects, visible shapes, colliders,
   hazard coverage % of the camera rect (raster 128x72).
6. `cursor_resolve {ids, frame}`: world rect corners, effective layer, resolved span
   (`FrameSpanFitMath.TryResolve`), `plays`, active.
7. `explain {id, frame}`: the first matching reason of: outside its span; span resolved away by its
   parent; orphan; zero size; inactive; colour alpha 0; off camera; capacity overflow. Tests on
   purpose-built levels, one per reason.
8. `RectTransform2DMath.WorldToLocal` + tests (round trip against `Apply` with rotation, scale,
   anchors, pivot; zero parent scale -> failure; roots are identity). `edit_batch` `key` on `position`
   accepts `space: "world"` (root: unchanged; child: converted with the parent's global transform and
   the child's anchors/pivot from the probe at that frame; a non-literal position value is refused).
9. `AgentCaptureService`: the S3 sequence; refuses with `user_busy`; aborts with `preempted` on
   `Interrupted` and then never restores the playhead; otherwise restores per
   `PlayheadAfterCapture`. `view_capture`, `view_filmstrip` (sequential captures + `ContactSheet`,
   labels = frame, plus `bar.beat` once Phase 4 exists), `playhead_get/set`. Test the restore logic
   against a fake player interface.
10. `shapes_atlas {filter?}`: shapes drawn by the schematic rasteriser in a grid with ids, cached per
    session.
11. Presence: the badge (connected / working: caption) with Stop (disconnects; refuses reconnection
    until clicked again); `PlayheadAfterCapture` and `RevealAiEdits` (select + `PingSelectionService
    .Ping` of a batch's created/changed ids) in the MCP settings; strings.
12. Server tools returning images via `ImageContentBlock.FromBytes`.

**Verification:** SDK and UnityExtensions tests; Pinpoint assemblies. By hand: ask for a schematic at
a busy frame (shapes and red outlines where bullets are); a filmstrip of 6 frames while idle; touch the
timeline during a filmstrip -> `preempted`, playhead stays where touched; with Return mode an
uninterrupted capture puts the playhead back.

### Phase 4 - music

> **Progress (2026-10-11):** steps 1-8 landed (three chunks). Automated: `BH.SDK.Tests` 2047/2047,
> `BH.SDK.Mcp.Tests` 71/71, Unity EditMode Pinpoint assemblies (the six of Phase 1) 5892/5892; the
> trimmed win-x64 server lists 49 tools (30.4 MB). The algorithm, its measured accuracy on synthetic
> tracks and the `MusicGrid` convention are in the SDK's `Docs/MUSIC.md`. Live smoke in Play mode
> (level `3a3c260c-...`, a 270 s chiptune track): `music_analyze` 3.8 s cold, 169 ms from the session
> cache; 167 BPM at confidence 0.49 and ambiguity 1.0, which the notes report honestly (half/double
> may be the beat - not judged by ear); `beatgrid_propose` -> `beatgrid_apply` = one History node,
> undone; `bar:17` = f1399, a bar = 86 frames (167 BPM at 60 fps); `music_table`, `music_strip`,
> `music_check`; `view_filmstrip` labels `F1399 17.1`; `edit_batch create start bar:5 duration 2bars`
> = f364 + 173; `music_play s:20..s:23` 3.01 s, playhead back; an author pause mid-play ->
> `preempted`, playhead left there. The smoke found the disk cache never written: the file was named
> `sha256:<hex>.json` (illegal on Windows) - now the bare hex. Where the code forced a different shape:
> - **Analysis.** Onset times refined on 1 ms band energy (an STFT frame is up to a hop off, missing
>   the 5 ms target); the tempo score multiplies the strength share near beats by the share of beats
>   with an onset (the plan's score always prefers double tempo), then a least-squares refine;
>   `MinOnsetStrength`, `StrongPercentile`, `LowConfidence` = 0.5 added; equal-letter neighbouring
>   sections merge; no tempo -> 8 s section windows. `AudioMap` adds `version` (cache invalidation),
>   `downbeat.seconds`, per-band section means.
> - **Time.** Musical forms need a `TimeAddressContext` (`AgentTimeContext.Of(level)`, built once per
>   call, markers by name case-insensitive, the earliest of a repeated name); a musical duration counts
>   from its start (`fromFrame`), else only a single-tempo grid answers. Old context-free overloads
>   answer "the level has no beat grid" for a musical input. `level.create` parses with no context.
> - **Play.** `AgentRules.MaxPlaySeconds` = 45 (the call answers after playback; the server's call
>   timeout is 60). The AI's own playback is held out of `IsAuthorBusy` (`HoldPlayback`); a preempt
>   stops the sound it started and leaves the playhead. The loop range is off while it plays.
> - **Beat grid.** `beatgrid.apply` removes contained segments, splits a straddling one
>   (`OpLevelBeatSplit` keeps its grid) and trims the overlapped edge, checking the segment count before
>   each split (a split on a full level silently does nothing). With no level grid, table and strip
>   follow the proposal; `music.check` refuses. Clip seconds map through the track's own `Speed`; speed
>   keys are not followed. `music.check`/`music.play`/`beatgrid.apply` answer `prefab_mode`.
> - **Not covered by automated tests** (no Newtonsoft or game registries in the test bed): the service
>   on a real clip and its disk cache, handlers end to end, strip rendering, `PlayAsync` live.

**Depends on:** Phase 3 landed; S4 passed.

**Files**
- `BH.SDK/Services/AudioAnalysis/` (pure, thread-safe): `Fft.cs`, `AudioAnalysisRules.cs`,
  `AudioAnalysisSettings.cs`, `AudioMap.cs`, `AudioAnalyzer.cs`, `CLAUDE.md`.
- `BH.SDK/Agent/MusicGrid.cs`; `TimeAddress` musical forms.
- `Services/GameEditor/Agent/AudioAnalysisService.cs`, `Music/*Handlers.cs`;
  `Services/GameEditor/Agent/Steps/BeatGridStep.cs`.

**Steps**
1. `Fft` (radix-2, in place) + test against a known sine.
2. `AudioAnalyzer.Analyze(float[] mono, int sampleRate, AudioAnalysisSettings) -> AudioMap`:
   STFT `FrameSize` 2048, `Hop` 512, Hann; bands low < 150 Hz, mid 150-4000 Hz, high > 4000 Hz;
   envelopes (rms, low, mid, high) at `EnvelopeRate` 100 Hz normalised by their 99th percentile and
   stored 0..255; onsets per band = half-wave rectified spectral flux, adaptive threshold (moving
   median 0.5 s + delta), min gap 50 ms, `[seconds, strength]`; tempo fit = brute force BPM over
   `MinBpm` 60 .. `MaxBpm` 200 step 0.5, then 0.02 around the best, phase in 4 ms steps, score = onset
   strength at predicted beats with a Gaussian sigma 20 ms, reporting `confidence` (best vs median
   score), `ambiguity` (half/double tempo score / best), `driftMs` (median low-band residual, first vs
   last third); downbeat phase over `BeatsPerBar` candidates (low band on beat 1 + mid band on beats 2
   and 4) with `confidence`; section candidates = cosine novelty between consecutive 4-bar feature
   windows, peaks -> boundaries on downbeats, energy class `low/mid/high` and a similarity letter
   (A, B, A'); `notes` sentences for low confidence, ambiguity over 0.8, drift over 15 ms, sections
   with no low-band onsets.
3. Tests with synthetic signals generated in the test: a 120 BPM 4/4 click track with accented
   downbeats and a 97.3 BPM one with an offset fit within 0.05 BPM and 5 ms phase, downbeat found;
   silence -> no onsets and a low-confidence note; every-other-beat track -> ambiguity reported.
4. `MusicGrid` (the convention above) + `TimeAddress` musical forms + tests (two segments, tempo
   change, gap; out-of-segment addresses error).
5. `AudioAnalysisService`: `GetData` -> mono -> `UniTask.SwitchToThreadPool` -> analyse -> cache
   `<persistent>/mcp/cache/audio/<sha256>.json` (`ContentHashUtils.Sha256(File.OpenRead(source))`).
6. Tools: `music_analyze` (summary + notes, never raw arrays); `music_table {from, to, by}` rows like
   `bar 17 | f 1840 | L7 M5 H3 | low 4 mid 2 high 8 | peak f 1843`; `music_strip {from, to}` PNG
   (three band rows as heat, bar lines, beat ticks, markers, ticks where collider objects start);
   `music_resolve`; `music_check {tolerance}`; `music_play {from, to}` (a capture-like takeover that
   plays in real time and restores per setting; aborted by author input).
7. `beatgrid_propose` (segments from the analysis, not applied) and `beatgrid_apply` as one batch:
   remove or resize overlapping segments first (`OpLevelBeatRemove`/`OpLevelBeatSpan`), then
   `OpLevelBeatAdd.Init(span, bpm, offset, beatsPerBar)`; a refused add fails the batch.
8. `edit_batch` accepts musical times everywhere a time goes; `view_filmstrip` labels gain
   `bar.beat`.

**Verification:** SDK tests; Pinpoint assemblies. By hand: on a level with music, `music_analyze`
reports a BPM the author agrees with; `beatgrid_apply` draws a grid that lines up with the waveform;
`music_play bar:17..bar:19` plays exactly those bars.

### Phase 5 - level context and the guide

> **Progress (2026-10-11):** steps 1-10 landed (three chunks). Automated: `BH.SDK.Tests` 2097/2097,
> `BH.SDK.Mcp.Tests` 76/76, Unity EditMode Pinpoint assemblies (the six of Phase 1) 5965/5965; the
> trimmed win-x64 server lists 53 tools and 3 prompts (`prompts/get` answers from the trimmed binary).
> Build: `WIN_FREE_Debug` through `manage_build` with no `mcp-guide` folder in the repo beforehand -
> succeeded in 360 s; `GuideBuildStep` rendered during preprocess and the player's
> `StreamingAssets/mcp-guide` holds all 11 topics (85 KB, no `{{` left), identical to the copy in
> `Assets/StreamingAssets/mcp-guide` (gitignored, `.meta` included). So preprocess-written files ARE
> picked up; no freshness check needed. As in S1, the build left `WIN_FREE_Debug` active - switched
> back to `ANDROID_RUSTORE_Release`. Where the code forced a different shape:
> - **Names.** `CONTEXT.md` is the one upper-case name `AiFolderRules` accepts (the plan's pattern
>   rejects it); `context.md` and other case variants are refused (the same file on Windows), as are
>   Windows device names and names too long for a tar header. `guide.get` keeps the `area.verb` rule
>   (`MethodNames_AreUnique_AndAreaDotVerb`), so the tool is `guide_get` and the server instructions
>   say `guide_get` - the one word changed in that text. Handlers are `AgentContextHandlers`,
>   `AgentGuideHandlers`, with `AiContextFolder` the one owner of `ai/` IO.
> - **Archive.** `LevelArchiveBuilder.BuildAsync` gained a `LevelExportMode` overload (the old one
>   means `Folder`: Workshop staging and tests); `LevelArchiveService.WriteAsync` passes the mode.
>   Protected = `FolderProtectedLevel`, `TarGzProtected`, `ZipProtected`, `ZipEncrypted`. An unreadable
>   manifest is withheld. No manifest at all: `ai/` files are ordinary leftovers (counted as dropped).
>   Byte identity for a level without `ai/` is pinned on the zip and on the tar AFTER gunzip: BCL
>   `GZipStream` compresses differently on Mono and .NET 8.
> - **Copy.** `LevelCopyService` copies `ai/` from a folder source regardless of `share` (a local copy
>   is not sharing).
> - **Context.** `context.write` takes no `expectedRevision` (not a level edit); refusals in order
>   `forbidden` (not writable / no folder), `locked`, `invalid_params`, `forbidden` for
>   `manifest.json`, `busy`, `refused` (folder full). Allowed in Prefab Mode. Appending to a missing
>   `CONTEXT.md` starts from the skeleton. The manifest is created only by the write that creates `ai/`.
>   The server flattens `appendSection` into `heading` + `text`.
> - **Guide.** `ValuesYaml` refuses any line that is not a comment, blank, `key: "string"` or
>   `key: number`. Each rendered page starts with its `Source:` URL; `[[x#A]]` -> "Title (A)",
>   `![[img]]` -> "(image: img)". `RenderAll` writes nothing on any failure and removes stale files.
>   `mcp` renders as a stub with a warning until Phase 6 writes the page. `guide.get` reads through
>   `WebRequestUtils.LoadText` (works inside an APK).
> - **Hints.** New keys `context-missing`, `context-not-undoable`; repeat suppression was already in
>   the server (Phase 1).
> - **Live smoke** (Play mode, published server): on the author's level, reads only - `context_list`
>   (`exists: false` + the `context-missing` hint), `context_read` empty, `guide_get` index/time,
>   `not_found` for an unknown topic listing the topics. On a throwaway level (`level_create`, deleted
>   afterwards): `context_write heading Decisions` creates `ai/CONTEXT.md` from the skeleton with the
>   text under `# Decisions` plus `manifest.json` (`share: true`); a second file `plan.md`;
>   `manifest.json` -> `forbidden`, `Bad Name.md` -> `invalid_params`; `context_list` shows both.
>   Not checked live: the share toggle by eye, export with it on/off/protected.

**Depends on:** Phase 1 landed.

**Files**
- `BH.SDK/Models/FileNames.cs` - `AiDirectory = "ai"`, `AiContextFile = "CONTEXT.md"`,
  `AiManifestFile = "manifest.json"`.
- `BH.SDK/Agent/AiFolderManifest.cs` (plain DTO: `Format` = 1, `Share` = true), `AiFolderRules.cs`
  (extensions, name pattern, size limits).
- `BH.SDK/Services/LevelArchive/LevelArchiveBuilder.cs` (+ a report code
  `archive.ai_context_withheld`).
- `Services/GameEditor/Services/LevelCopyService.cs`.
- `Services/GameEditor/ViewsUnmanaged/LevelMetadataView.cs` + its uxml (`metadata-level-ai` block).
- `Services/GameEditor/Agent/ContextHandlers.cs`, `GuideHandlers.cs`.
- `Services/Editor/Agent/GuideRenderer.cs`, `ValuesYaml.cs` (flat reader), `GuideBuildStep.cs`
  (`IPreprocessBuildWithReport`, modelled on `BuildSpecSceneProcessor`), menu `Tools/MCP/Render Guide`.
- `BH.SDK/Agent/AgentGuideManifest.cs`; `Mcp~/Prompts/*.cs`.
- `.gitignore` - `/[Aa]ssets/StreamingAssets/mcp-guide*`.

**Steps**
1. Constants, manifest DTO, rules + tests (names, extensions, limits).
2. `context_list`, `context_read {file?}` (default `CONTEXT.md`; missing -> empty + a hint that the AI
   may create it), `context_write {file, content | appendSection: {heading, text}}`: writes through
   `FileLoaderService.WriteTextAtomic` behind `BusyGateService.TryEnter` (the handler's own write, not
   an `EditorService` method); creates `ai/` and the manifest on the first write only.
3. `LevelArchiveBuilder`: when `levelStore` has `ai/manifest.json` with `Share` not false and the mode
   is not protected (decision 11), add every `ai/` file passing `AiFolderRules` through
   `Reserve`/`_packedStorePaths`; when withheld, exclude `ai/` from `CountUnreferencedAsync` and report
   `archive.ai_context_withheld` instead. Tests: a level without `ai/` gives byte-identical output to
   the pre-change builder (unencrypted tar.gz and zip; not `ZipEncrypted`/`.gpg`, which salt randomly);
   with `ai/` it is packed; with `share: false` and in `FolderProtected` it is withheld and not counted
   as dropped.
4. Import: no change (`CopyResourcesAsync` keeps subfolders). Test that an archive with `ai/` imports
   to `ai/CONTEXT.md` when "import resources" is on.
5. `LevelCopyService`: when the source `BaseLocation` is a filesystem directory, also copy the `ai/`
   files that pass `AiFolderRules`; otherwise copy nothing of `ai/` and log it once. Test with a
   directory source.
6. `LevelMetadataView`: a toggle "Share AI context with this level" inside the `metadata-level-ai`
   block, visible only when `ai/` exists, writing the manifest behind the busy gate (a file, not an
   operation, not undoable - its tooltip says so). Strings.
7. Guide: `AgentGuideManifest` (topics `index`, `coordinates`, `time`, `randomness`, `prefabs`,
   `shapes`, `avatar`, `generators`, `design`, `context`, `mcp`; each -> DocsPublic en paths, chosen by
   reading `DocsPublic/en/docs/`), `ValuesYaml` + tests, `GuideRenderer` + tests (`{{v:}}`, `{{ui:}}`,
   unknown key -> error, wiki links, frontmatter), the menu, `GuideBuildStep`. Then build once and
   confirm the rendered files are inside the player's StreamingAssets; if a file written during
   preprocess is not picked up, change `GuideBuildStep` to verify freshness and throw
   `BuildFailedException` telling the author to run the menu, and record that in the progress note.
8. `guide.get` handler + `guide` tool; the `context` topic is the `CONTEXT.md` skeleton
   (`# Brief`, `# Music`, `# Sections`, `# Decisions`, `# Author remarks`, `# Open questions`).
9. MCP prompts in the server.
10. The full hint set with repeat suppression in the server.

**Verification:** SDK tests; Pinpoint assemblies; a Windows build containing the rendered guide. By
hand: the AI writes context, the level's folder shows `ai/CONTEXT.md`; Export -> the archive contains
it; with the toggle off it does not; a protected export never does.

### Phase 6 - packaging and public documentation

> **Progress (2026-10-11):** steps 1-5 landed (two chunks). Automated: Unity EditMode Pinpoint
> assemblies (the six of Phase 1) 5975/5975 (the guide renders the real DocsPublic, the `mcp` topic
> now a page), the new layout and client-config tests 18/18, `BH.SDK.Tests` 2097/2097. Build:
> `WIN_FREE_Debug` through `manage_build`, 159 s, succeeded; the player folder holds `mcp/bh-mcp.exe`
> (30.4 MB, not the plan's 22 MB - see Open risks) answering 53 tools and 3 prompts, and the 11 guide
> topics; the active profile switched back to `ANDROID_RUSTORE_Release` afterwards. NOT verified: an
> MCP client connecting to a BUILT game (a Debug build made from the Android-active Editor carries the
> wrong platform's Addressables, S1) - the author's, on a real Release build. Where the code forced a
> different shape:
> - **One owner of the binary's place.** `Services.Shared`'s `AgentServerFiles` (binary name, RID,
>   the `mcp` folder, `InstalledBinary`) is used by `McpClientConfig` (Services.Root) and
>   `AgentServerLayout` (Services.Editor), which cannot see each other; a test pins that both agree.
> - **Publish.** `dotnet publish <csproj> -c Release -r <rid> -o <root>/Temp/AgentServer/<rid>
>   --disable-build-servers` (no `-p:` flags; build servers would hold the redirected streams open),
>   then only the binary is copied into the player (publish also leaves a `.pdb` and the SDK's XML
>   docs). `AgentServerBuildStep.PublishTimeout`; a failure logs the whole output and throws
>   `BuildFailedException` saying the player is already written without the server.
> - **Not handled:** a macOS build as an Xcode project; a Linux/macOS binary published on Windows gets
>   no executable bit (NTFS); macOS signing stays Phase 7.
> - **Public pages** (en, ru, zh): new `2_editor/5_workflow/7_ai-assistant.md`; updated editor
>   settings (AI agent section), export and protection, publishing, plus metadata (the AI flag set in
>   the first batch's step), the glossary ("AI Assistant") and the workflow index. New `values.yaml`
>   keys `mcp.port-min`, `mcp.port-max`, `mcp.max-play-seconds`, `mcp.ai-file-max-kb`,
>   `mcp.ai-folder-max-mb`. Contributor doc: `Docs/Architecture/LEVEL_MCP.md`, root `CLAUDE.md` map row.

**Depends on:** Phases 1-5 landed.

**Files**
- `Services/Editor/Build/AgentServerBuildStep.cs` (`IPreprocessBuildWithReport` +
  `IPostprocessBuildWithReport`) and `AgentServerLayout.cs` (pure: target -> RIDs and output path).
- DocsPublic (follow `DocsPublic/CLAUDE.md`: en, ru, zh at one path; `values.yaml` for owned numbers;
  `{{ui:}}` labels; `compare-translations`): new `2_editor/5_workflow/7_ai-assistant.md`; updates to
  `2_editor/7_reference/14_editor-settings.md` (MCP section),
  `2_editor/7_reference/13_export-and-protection.md` (what an archive carries now, decision 11) and
  `2_editor/7_reference/17_publishing.md` (`ai/` travels with an upload unless opted out).
- `Docs/Architecture/LEVEL_MCP.md`; a row in the root `CLAUDE.md` map.

**Steps**
1. `AgentServerLayout` + EditMode test: StandaloneWindows64 -> `win-x64`, `<dir of outputPath>/mcp/`;
   StandaloneLinux64 -> `linux-x64`, same; StandaloneOSX -> `osx-arm64` and `osx-x64`,
   `<outputPath .app>/Contents/Resources/mcp/<rid>/`.
2. Preprocess: for those targets, require `EditorApplication.applicationContentsPath +
   "/DotNetSdk/dotnet(.exe)"` to exist, else `BuildFailedException`. Postprocess: run
   `dotnet publish Assets/Plugins/BH.SDK/Mcp~/BH.SDK.Mcp.csproj -c Release -r <rid> -o <path>`
   (changed: no `-p:` flags - the csproj sets the shipped shape, see Phase 1's Publish note) with
   `System.Diagnostics.Process` (Editor code); on failure, fail the report loudly (the player is
   already written; say so in the error).
3. The Copy client config paths of Phase 1 step 16 verified against a real build.
4. Public pages (what it is; connecting any MCP client; what the AI can and cannot do; author
   priority; the `ai/` folder, that it ships with the level by default and never in protected
   exports; the settings).
5. `Docs/Architecture/LEVEL_MCP.md`: two frames one picture, raw TCP, revisions, author priority,
   `OpAgentBatch`, no bump, the trim rule; root `CLAUDE.md` map row ("How does an AI co-author drive
   the editor?").

**Verification:** a Windows Release build contains `mcp/bh-mcp.exe` (about 22 MB); an MCP client
configured from Copy client config connects to the built game; `compare-translations` passes.

### Phase 7 - later, not planned here

- GPU sketch of the AI cursor (`CommandBuffer.DrawMesh` + `MaterialPropertyBlock` per shape into a
  render texture; corner colours live in `UnityPerMaterial`, so one draw per shape).
- Bot playtest tool (Reflex / Warm over a range, deaths and dash use) with an offline stepping mode
  that does not hold the author's playhead for minutes.
- External heavy audio analysis (stems, lyric alignment) importing an `AudioMap`-shaped JSON.
- A cue sheet that re-times AI-placed content after the author edits the tempo map.
- An AI highlight colour distinct from the author's selection.
- macOS code signing / notarisation of the shipped server.

## Verification (whole plan)

> **Result (2026-10-11):** every project EditMode assembly once at the end - the six of Phase 1
> 5975/5975 plus `Shared.Tests`, `GamePlayer.Tests`, `Services.Menu.Tests`, `Specifics.Shared.Tests`,
> `BH.SDK.UnityExtensions.Tests` 1870/1870 (`5_extreme` included: `run_tests` cannot exclude it);
> `BH.SDK.Tests` 2097/2097 and `BH.SDK.Mcp.Tests` 76/76 headless. The end-to-end run with a real MCP
> client is the author's (below), as is S2's open half.

- Every phase's own verification, with the test totals reported.
- At the end, Broad mode once (`Docs/TESTING.md`).
- By hand, end to end: the author opens a level with music, enables MCP, asks the AI to "build the
  first chorus on the beat". Expected: the AI reads `ai/CONTEXT.md` (absent -> it says so), runs
  `music_analyze`, proposes sections, asks the author to listen with `music_play`, builds in captioned
  batches (each one undo step), looks with `view_schematic` and a `view_filmstrip`, writes
  `ai/CONTEXT.md`; touching the timeline during a filmstrip makes the AI report `preempted` and leave
  the playhead where the author put it.

## Out of scope

- Headless operation, a level server, running without the game open.
- Mobile and remote/LAN connections.
- Any on-disk model change (if a step seems to need one, the plan is wrong - stop).
- Publishing, deleting, overwriting another level or file by the AI - permanently.
- Opening the editor screen from the menu on the AI's behalf.
- Several simultaneous MCP clients.
- Translating the AI-facing `guide` (rendered from the en pages).

## Open risks

- **Server size:** ~22 MB (Windows) to ~31 MB (Linux/macOS) per platform, measured in S2; the Phase 1
  server (SDK + Newtonsoft inside) is 30.2 MB on win-x64, so expect more on Linux/macOS. If too much
  for the store depots, the fallback is framework-dependent publish plus a ".NET 8 runtime required"
  note - an author decision.
- **Effect stills after a seek** are reproducible but only approximately equal to continuous play; the
  vision guide topic says so.
- **Two game instances** (Editor and a build) share the endpoint file; the last to start wins; the pid
  tells the server which one it reached.
- **Guide files written during preprocess** may not reach the same build; Phase 5 step 7 has the
  fallback.

## After completion (2026-10-11)

Changed after the phases closed, so paths above that name the old place are historical:

- The server left the SDK: it is its own repository, [bullet-hero/mcp](https://github.com/bullet-hero/mcp),
  checked out as the `BH.MCP` submodule in the game root, namespace `BH.MCP`. Inside the game it
  compiles against the game's SDK through `BH.MCP.host.props`; on its own, against its `BH.SDK`
  submodule. `Mcp~/` no longer exists.
- The binary is `Bullet Hero MCP(.exe)` with its own icon, written beside the game's executable on
  Windows and Linux (no `mcp/` folder); macOS keeps `Contents/Resources/mcp/<rid>/`.
- Current facts: `Docs/Architecture/LEVEL_MCP.md` and `BH.MCP/README.md`.
