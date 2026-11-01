# AGENTS.md - Assets/Code/Services/Root/Models

Read `Assets/Code/Services/Root/AGENTS.md` first - it carries the mental model, the folder index and the
layer-wide conventions. This file is folder-local.


## Models/

- `Models/PlayData.cs` - the single serialized mutable playback-state blob (`[Serializable]`, not a
  `ScriptableObject` - held as a field on `RootScope` and injected via `RegisterInstance`). Mixes
  freely-writable fields (`playLevel`, `timeLevel`, `speedModifier`, ...) with `[ReadOnly]`
  NaughtyAttributes-marked fields that are computed/owned by `PlayerService`
  (`frameLevel`, `levelInitialized`, `initialized`) or by `GameEditor.EditorPanelsService`
  (`loopRangeActive`/`loopWraps`/`loopStartFrame`/`loopEndFrame` - `PlayerService.ApplyLoop()` no-ops while
  `loopRangeActive` is false; they're reset every `PlayerService.InitLevel()` so
  a stale Editor-session loop range can never leak into Menu/Game playback).
  **`GameData.PlayerTime` is the inframe clock's SNAPSHOT and a stopped clock reports a ZERO
  delta**: `PlayerService.ProcessTime` writes it on both branches of `playInframe`, not only while
  it runs. It used to be left untouched while paused, so it carried a frozen `Time` beside the
  `DeltaTime` of a frame that was no longer happening - and every consumer that tests a window
  against `Time` (the dash, the knockback) held it open forever while every `speed * DeltaTime`
  step went on moving. Pausing mid-dash slid the avatar across a level whose effects and both
  counters had stopped; see `Docs/Issues/MOVEMENT_HISTORY.md` §12.
- `Models/ScopeManagerSettings.cs` - `ScriptableObject`, `BootKey` (string) + `Bindings`
  (`ScopeBinding[]` of `Key ↔ LifetimeScope` prefab pairs) consumed by `ScopeManager`.
- `Models/UserLoggerSettings.cs` - `ScriptableObject`, ring-buffer `Capacity` + per-`UserLogger.Type`
  `Colors`/`Textures` arrays (index-aligned to the `Type` enum, see `UserLogger` above), plus
  `MaxReportEntries` (default 200) - caps how many retained log lines `ErrorReportService` embeds in
  a crash report.
- `Models/ErrorReport.cs` - `ErrorSource` enum + `ErrorReport` readonly struct, see
  `ErrorReportService` above.
