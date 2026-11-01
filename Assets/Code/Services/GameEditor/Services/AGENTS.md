# AGENTS.md - `Assets/Code/Services/GameEditor/Services`

Read `Assets/Code/Services/GameEditor/AGENTS.md` first - it carries the composition root, the folder
map and the assembly-wide conventions. This file is folder-local.

DI singletons with editor-domain logic, no UXML of their own - Views consume them. Brackets name the
doc under `Docs/Editor/` holding the full statement; `EDITOR_SERVICES.md` is the default home.

## Folder index

- `Search/` - the editor's half of search: providers, invalidation, commands, both surfaces
  (`Assets/Code/Services/GameEditor/Services/Search/AGENTS.md`).
- `Share/` - every way something leaves the device, one `IShareDestination` per destination
  [EDITOR_SERVICES, "Everything that leaves the device"].

## Selection

- **`SelectionService` has three channels**: `OnAdd`/`OnRemove` per id, `OnChanged` once per real
  mutation (what every multi-bind rebuilds off), `OnReaffirm` the visual-only replay after every edit -
  **nothing that binds data may hear it**. The picker is `OverlapDetectionProvider.PickAll`; effect
  bounds are per click (`TempJob`), never kept [CLIPBOARD_AND_MULTISELECT, "SelectionService"].
- **`SelectionRevealService` is not `SelectionService.OnAdd`** - it reveals only a genuinely NEW
  selection, scrolls and never navigates, is LEVEL-ONLY; `Reveal(ObjectId)` is Ping's way past it.
- **Ping**: walk order remembered (`Utils/PingCycle`), reset by `SelectionService.OnChanged` alone; an
  object outside the frame is skipped, never dropped. Frames into `input-panel`, not the screen.
- **Key/object selection are mutually exclusive** (`KeySelectionService`, `AudioSelectionService`).
- **A delete takes the SUBTREE** (`ObjectSubtreeUtils.CollectIds`, deepest first) or leaves orphans;
  which domains is `EditorInputRoles.ResolveDeleteTargets`' answer.
- **`SelectionSummaryService`** alone formats `Select (N)` / `No Selection` and decides the press.

## Folding, timelines, spans

- **`ExpansionService`**: two instances (`GameEditorSettings.Interface.SyncTimelineExpansion`), level
  and template scopes kept apart, `LevelTimeline` asked BY NAME; the mask is PULLED; a moved mask bit
  ends in `ResetExceptions` + `Notify`, the sync flip CLEARS every scope; `Notify()` by the WRITER.
- **`TimelineFoldService`** drives a mixed selection to ONE state; writes nothing to the level.
- **Tool shortcuts** (`TimelineToolShortcutService`, `v`/`n`/`c`) do nothing when the tab's timeline
  lacks the tool; `TimelineToolTabResetService` + `TimelineToolShortcuts.ScopeOf` are the only places
  `BottomPanelTab` meets `TimelineToolScope`.
- **`FrameSpanContextService.GetShownSpan` is the one "span as DRAWN"** - loop range, ruler and scrub
  all read it (`EditorPanelsService.UpdateLoopRange`) [PANELS]; a template root answers the scope's
  own timeline (`Prefab.Root.Span` is read by nothing).

## Saving and level state [SAVING_AND_DIRTY_STATE]

- **`EditorService.WriteCaptured` is the only caller of `OperationBuffer.ResetDirty()`.**
- **A save validates the SNAPSHOT, after the write, off the main thread, reports and NEVER repairs.**
- **Autosave is POLICY only** - one snapshot, one serialization (`TryCaptureSave`/`SaveCaptured`).
- **The level's demand is measured AFTER an explicit save, a slice per frame** (`LevelDemandMeasureService`),
  never inside the save's freeze, where it cost seconds (`Docs/Architecture/PERFORMANCE_RATING.md`).
- **`LevelDurationSyncService` mirrors the length on every edit**; `DenormaliseDuration` is a COUNT.
- **Backups list reads file NAMES only; a pooled row's `clickable` is REPLACED per bind.**
- `LevelDirtyService` + `UnsavedChangesGuard` are the one gate; `EditorReadOnlyService` +
  `OperationHistoryJumpService` are the History tab (`Docs/Architecture/OPERATION_GRAPH.md`).

## Level Settings tabs [EDITOR_SERVICES]

- **Rules: no severity filter** - `FixOne(index)` indexes the SERVICE's list; rows snapshot
  (`Models/RuleIssueEntry`).
- **Raw (`RawEditService`) validates NOTHING, on purpose** - don't add a check; read Prefab Mode off
  `GameData.ActivePrefabId`, never inject `PrefabModeService` (VContainer cycle); an external
  `AnyApplied` drops the draft.

## Resources, prefabs, sharing

- **Every import goes through `CollectionImportService`** - one answer (ask) for an id the level has;
  files load BEFORE staging; `LibraryPickStaging` for pickers [LEVEL_RESOURCES].
- **`ExportToLibrary` takes no format** - it reads `GameEditorSettings.Serialization.ResourcesMode`
  [LEVEL_RESOURCES].
- **Prefab Mode clears the selection on EVERY transition** (`PrefabModeStack`,
  `PrefabModeFrame.Selection`); `PrefabFlattenService`/`PrefabPackService` are the only flatten/pack
  sources [PREFAB_MODE].
- **Share destinations are capabilities, never platform names**; each `IShareSession` runs its own
  check. `WorkshopPublishService` refuses a protected level; archive import is `gen_level_archive`.
- **`LevelCopyService` copies the files the model names**, plus the `ai/` files passing `AiFolderRules`
  when the source is a listable folder (an APK location is not; that is logged, nothing is copied).

## Viewport, avatar, sound

- **Selection border**: constant on-screen weight, `scale` divided out, `size` not; one strip per
  corner, opposite edges the same way; `MaxDashesPerStrip` [VIEWPORT_OVERLAYS, "The selection border"].
- **`EditorAvatarService`'s toggle is the touch-ownership switch**; `BotControl` is one bool ->
  `BotKind.Reflex`; `ActiveDefault` off everywhere [PREVIEW_AVATAR].
- **`EditorSoundService` is the only sound here** (`Docs/Architecture/INTERFACE_SOUND.md`).
- **Preview toggles reset their `LevelPlayer` flag in `Dispose`** (`EditorAudioMuteService`,
  `EditorPostProcessingService`, `RoutineCapacityGrowth`). `AudioDurationReader` never throws.

## Docs

| Question | File |
|---|---|
| reveal, ping, delete, folding, tools, spans, Rules/Raw, sharing | `Docs/Editor/EDITOR_SERVICES.md` |
| `SelectionService`, clipboard, multi-select | `Docs/Editor/CLIPBOARD_AND_MULTISELECT.md` |
| saving, dirty flag, autosave, backups, `EditorService` | `Docs/Editor/SAVING_AND_DIRTY_STATE.md` |
| panels and the loop range | `Docs/Editor/PANELS.md` |
| Prefab Mode, flatten, pack | `Docs/Editor/PREFAB_MODE.md` |
| resources, imports, the device library | `Docs/Editor/LEVEL_RESOURCES.md` |
| overlays, gizmos, grid, colliders, `EditorPreviewModeService`, the selection border | `Docs/Editor/VIEWPORT_OVERLAYS.md` |
| the preview avatar | `Docs/Editor/PREVIEW_AVATAR.md` |
| the History tab | `Docs/Architecture/OPERATION_GRAPH.md` |
