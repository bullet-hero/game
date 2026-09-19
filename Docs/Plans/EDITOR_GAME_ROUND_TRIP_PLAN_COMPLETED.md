# Editor → Game → Editor round trip

**Goal:** returning from a test run hands the editor back the state it left — the inframe clock
running, the camera rect / selection outline / gizmo dashes alive, the preview player recreated, the
playhead and the editor's own speed where the author had them.

## Context

`FIXES_3.md`'s Hard item "Entering the game and returning to the editor produces bugs": the camera
and the selection disappear, the player is not rendered. The cause was NOT unknown after all, and
nothing about it is a scope-lifecycle race — it is a plain asymmetry between the two ways a level
leaves the editor.

The round trip deliberately keeps the level in `LevelState` (`GameData.IsEditorRoundTrip`):
`EditorService` skips `DisposeLevel` on the way out and `GameEntryPoint` skips `InitLevel` on the
way in, calling `PlayerService.ResumeExistingLevel` instead. What has no counterpart is the way
BACK. `PlayData` and `PlayerService`'s lifecycle flags are ROOT state — they survive the swap — and
on an ordinary editor open they are established by `InitLevel`, which the returning session never
runs.

Five facts cross the swap wrong. All of them are read off the code; the first two are the reported
symptoms.

1. **`PlayData.playInframe` comes back FALSE.** `GameEntryPoint.Dispose` takes the round-trip branch
   and calls `PlayerService.Stop()` → `Pause()`, which clears `playLevel` AND `playInframe`. The
   ordinary exit goes through `DisposeLevel` → `Exit()`, which clears `playLevel` and leaves
   `playInframe` TRUE, and the next session's `InitLevel` → `Restart` → `Resume` sets it anyway.
   Nothing in the returning editor session sets it, and `MarchingLinesPool.LateTick` early-returns on
   it — so `InframeCameraRectService`, `InframeSelectionService` and `GizmosOverlayService` never get
   their dashes expanded again. That is "the camera and the selection disappear", one flag, three
   surfaces. `PlayerService.ProcessTime` also stops writing `GameData.PlayerTime`'s delta, so every
   inframe animation is frozen, and `PlayerService.AllowInput` is false, so the preview player would
   not steer even if it existed.
2. **`PlayerService.IsStarted` comes back FALSE and `LevelStarted` never fires again.** The same
   `Stop()` runs `ObserveStop`. `ObserveStart` is reached only from `Resume`, which only `Restart`/
   `RestartFrom`/`Resume` call — none of which the returning session runs. `EditorAvatarService`
   creates the preview avatar in exactly two places: `OnLevelStarted` (the event that no longer
   fires) and `SetActive`, which returns early on `if (!IsLevelStarted) return;`. So `Active` is set
   from `ActiveDefault` and no avatar is ever made. That is "the player is not rendered".
3. **`PlayData.speedModifier` carries the RUN's speed into the editor.** `ResumeExistingLevel` →
   `Apply(playerInfo)` writes the launch screen's slider into it, and the editor's own speed control
   (`EditorView`, the speed label field) reads and writes the same field. Worse, `CheckpointService`
   drives it to 0 during a slowdown ramp — leaving a run mid-ramp hands the editor a level clock
   that cannot advance.
4. **`PlayData.timeLevel` is wherever the run ended.** The author's own playhead was overwritten by
   `ResumeExistingLevel` → `Restart` on the way out.
5. **`GameData.ActiveObjectScope`/`ActivePrefabId` stay pointed at a PREFAB TEMPLATE** when Play was
   pressed from inside Prefab Mode. `PrefabModeService`'s stack is scope state and comes back empty,
   nothing pops it — so the selection is scope-relative to a template nobody is looking at, in a
   session whose UI says it is editing the level, and every level surface gates itself off while
   `ActivePrefabId` is set. Only `SetLevel`/`ClearLevel` reset that pair, and the round trip runs
   neither. (This finding read "selection is genuinely dead, `Select` is a no-op there" until Prefab
   Mode got a real selection - the pair not being reset is still the defect, and the remedy is
   unchanged.)

**Decisions taken by the author (2026-09-20):** the editor comes back PAUSED (`playLevel` false,
`playInframe` true — not a `Restart`), with the playhead where it was before Play.

**Must not break:** the fast path itself. The round trip exists to skip the disk reload and the
registry reload, and nothing here may reintroduce either. The ordinary exits — editor → menu, game →
menu, a level opened fresh — go through `DisposeLevel`/`InitLevel` and must be untouched.

## Files

| Path | Created / modified |
|---|---|
| `Assets/Code/Services/Shared/EditorPlaybackHandoff.cs` | created — the snapshot and its two pure operations |
| `Assets/Code/Services/Shared/GameData.cs` | modified — carries the snapshot across the swap |
| `Assets/Code/Services/Root/Services/PlayerService.cs` | modified — `ResumeEditingExistingLevel` |
| `Assets/Code/Services/GameEditor/Services/EditorService.cs` | modified — take the snapshot on the way out; reset the object scope |
| `Assets/Code/Services/GameEditor/EditorEntryPoint.cs` | modified — hand the level back on the way in |
| `Assets/Code/Services/Root/Tests/EditorPlaybackHandoffTests.cs` | created |

No new assembly: `Services.Root.Tests` already exists and already references what is needed.

## Steps

### 1. The snapshot type

Create `Assets/Code/Services/Shared/EditorPlaybackHandoff.cs`, namespace `BH.Services.Shared`, next
to `GameData.cs`.

**It lives in `Services.Shared`, not beside `PlayData`, and its API is two floats rather than a
`PlayData`.** `GameData` is `Services.Shared`'s and has to hold the snapshot; `PlayData` is
`Services.Root.Models`', and `Services.Shared` does not reference `Services.Root` (the arrow runs the
other way — checked, `Services.Root`'s GUID is not in `Services.Shared.asmdef`). Taking `PlayData`
here would need an assembly reference, which is the author's to add (rule 5), and would invert the
layering to do it. So the struct names values, and `PlayerService` — which can see both — does the
two assignments.

A `readonly struct` with:

- `bool Captured` — false for `default`, which is what "no round trip is in flight" reads as.
- `float TimeLevel` — the editor's playhead, in seconds.
- `float SpeedModifier` — the editor's own speed field.
- `static EditorPlaybackHandoff Capture(float timeLevel, float speedModifier)` — `Captured` true.
- `void Resolve(out float timeLevel, out float speedModifier)` — the stored pair when `Captured`;
  `0f` and `1f` when it is not, so a session that somehow arrives without a snapshot still gets a
  sane clock rather than the run's leftovers.

It names ONLY those two values. `playLevel`/`playInframe` are the lifecycle's, not the snapshot's —
step 3 owns them, and carrying them here would be a second answer to the same question.

Carry a short header saying why the type exists: `PlayData` is root state and survives the scope
swap, so the round trip's two crossings need one place that says which of its fields belong to the
editor SESSION rather than to the run.

### 2. Carry it across the swap

In `Assets/Code/Services/Shared/GameData.cs`, beside `PlayerInfo`:

```csharp
/// <summary> The editor's own playback state, held across an Editor -> Game -> Editor round trip. </summary>
public EditorPlaybackHandoff EditorPlayback { get; private set; }

public void SetEditorPlayback(EditorPlaybackHandoff handoff) => EditorPlayback = handoff;
public void ClearEditorPlayback() => EditorPlayback = default;
```

`ClearAll` does not touch it; the round trip's own two call sites do (steps 4 and 5).

### 3. The editor's counterpart of `ResumeExistingLevel`

In `PlayerService`, directly below `ResumeExistingLevel` (they are a pair and should read as one):

```csharp
/// <summary> Hands a level already in LevelState back to an EDITOR session - the return leg of the
/// round trip ResumeExistingLevel opens. </summary>
public void ResumeEditingExistingLevel(EditorPlaybackHandoff handoff)
{
    handoff.Resolve(out var timeLevel, out var speedModifier);
    _data.timeLevel = timeLevel;
    _data.speedModifier = speedModifier;
    ResetLoopRange();

    _data.playLevel = false;
    _data.playInframe = true;

    ObserveStart();
    ForceUpdate();
}
```

Three things it deliberately is not: it is not `Restart` (that would replay the level from frame 1,
which is not what returning from a test run means), it is not `Resume` (`playLevel` stays false — the
editor comes back paused), and it does not touch `LevelState.Settings.Seed` (the run's seed is
playback state; the editor's own reseed button already owns that field, and the level is unchanged).

`ObserveStart` is what raises `IsStarted` and fires `LevelStarted`, which is the event
`EditorAvatarService` needs to exist at all. It is guarded by `IsStarted`, so calling it on a session
that somehow already started is a no-op.

The header above it states the invariant this pair now keeps: **`playInframe` is true in every scope
that is not mid-teardown**; the only thing that may leave it false is `Pause`, and only for as long
as the level is paused by the run itself.

### 4. Take the snapshot on the way out

In `EditorService.Initialize`, the disposable already branches on `IsEditorRoundTrip`:

```csharp
_disposables.Add(Disposable.Create(() =>
{
    _editorAvatar.DestroyIfExists();

    if (_gameData.IsEditorRoundTrip)
    {
        _gameData.SetEditorPlayback(EditorPlaybackHandoff.Capture(
            _playData.timeLevel, _playData.speedModifier));
        _gameData.ResetActiveScope();
        _playerService.ClearFrame();
        return;
    }

    _playerService.DisposeLevel();
}));
```

`_playData` is not injected into `EditorService` today — add it to the constructor (`PlayData` is a
root singleton, `EditorScope` needs no change).

`ResetActiveScope` is finding 5: leaving the editor with a template open must not hand the game — and
then the next editor session — a `GameData` claiming a prefab is being edited. The returning session
opens on the level, which is what its own UI already shows. (The alternative, restoring the open
template on the way back, needs `PrefabModeService` to re-enter a whole stack and is a feature, not
this fix — see Out of scope.)

### 5. Hand it back on the way in

In `EditorEntryPoint.StartAsync`, the round-trip branch:

```csharp
if (_gameData.IsEditorRoundTrip && _gameData.ValidLevel && _gameData.MetaInfo.IsValid())
{
    _playerService.ResumeEditingExistingLevel(_gameData.EditorPlayback);
    _gameData.ClearEditorPlayback();
    _gameData.ClearPlayerInfo();
    _viewManager.Show<EditorView>();
}
```

`PlayerService` is a new dependency of `EditorEntryPoint`; add it to the constructor.

**It has to be here and not in `EditorService.Initialize`.** `ObserveStart` fires `LevelStarted`
synchronously, and `EditorAvatarService` subscribes to it in its own `Initialize`. VContainer runs
every `IInitializable` before any `IStartable`/`IAsyncStartable`, so an entry point is the first
moment every subscriber of this scope is in place. Firing it from another `Initialize` would depend
on registration order inside `EditorScope`, which is exactly the kind of ordering this project does
not rely on elsewhere.

`ClearEditorPlayback` before `ClearPlayerInfo` so the pair reads as one consumption. Both are
"consume the handoff": after this line the session is an ordinary editor session.

### 6. Tests

Create `Assets/Code/Services/Root/Tests/EditorPlaybackHandoffTests.cs`. Rule 8 applies — `[Author]`
plus the two `[Category]` attributes, and `Metadata.cs` already exists in that folder, so nothing
else is needed there. Difficulty: `1_trivial` (pure struct over a plain class).

Cases:

1. `Capture` then `Resolve` returns both values exactly, including a fractional speed (`0.25f`).
2. `default(EditorPlaybackHandoff)` has `Captured == false` and resolves to `0f` / `1f` — name it
   for what it protects: an uncaptured handoff must not let a run's speed through.
3. A captured speed of `0f` (the author parked the editor's own speed field there) survives, while
   an uncaptured one resolves to `1f`. The pair is what keeps a checkpoint ramp left mid-slowdown
   out of the editor without overriding a value the author chose.
4. `Capture` sets `Captured`, and the struct is a value type — two captures of different values
   compare unequal field by field (pins that nothing is shared state).

## Verification

1. **Pinpoint** (`Docs/TESTING.md`): run `EditorPlaybackHandoffTests` alone, expect 4/4 (or the real count if a case splits).
2. **Pinpoint assemblies**: `Services.Root.Tests` plus `Services.GameEditor.Tests`, all green. Report
   the real numbers from `run_tests`; a total that did not move means the assembly did not compile
   (`Library/Bee/tundra.log.json`).
3. By hand, and this is the part no test reaches — in Play mode, open the editor on any level:
   - select an object (marching-ants outline visible), note the playhead frame and the speed field;
   - press Play, let the level run a few seconds, then Back to editor;
   - **expect**: the camera rect and the selection outline are drawn and their dashes crawl; the
     gizmo handles respond; the preview player is present exactly if
     `GameEditor.Player.ActiveDefault` is on, and steers; the playhead sits on the frame it was on
     before Play; the speed field reads what it read before Play; the level is paused.
   - repeat with the preview player toggled OFF before Play — it must stay off, not appear.
   - repeat having entered Prefab Mode before Play — the editor must come back on the LEVEL, with
     selection working, and the Prefab timeline must not highlight a template.
   - repeat dying into the checkpoint slowdown and pressing Back mid-ramp — the editor's speed field
     must read the editor's own value, not 0.
4. Tick the item in `Docs/FIXES_3.md` with the date and a one-line cause, and rename this plan to
   `EDITOR_GAME_ROUND_TRIP_PLAN_COMPLETED.md`.

## Execution notes (2026-09-20)

Executed as written, with two corrections worth recording:

- **Step 4's assumption about `_playData` was wrong** — `EditorService` already injects `PlayData`
  (field `_playData`), so no constructor change was needed there. `EditorEntryPoint` did need its
  new `PlayerService` parameter, as step 5 says.
- **The tree did not compile when execution started**, for reasons belonging to the previous
  session's nested-prefab work rather than to this plan. Two of them blocked every runtime assembly
  and were fixed here because nothing could be verified otherwise: a missing `using BH.SDK.Utils;`
  under `LocalTimelineView`'s `TryGetObject` call, and an extended property pattern
  (`_stack.Top is { Selection.Count: > 0 }`) in `PrefabModeService`, which C# 9 does not have. The
  remaining ten errors were in `Services.GameEditor.Tests` (a stale `PrefabModeFrame.Highlight` and
  `EditorInputRoles` signatures) and the author fixed those.

Tests after the change: `Services.Root.Tests` 115/115 (111 before, plus this plan's four),
`Services.GameEditor.Tests` + `Services.Shared.Tests` 1698/1698. Compile errors: 0.

## Out of scope

- **Restoring Prefab Mode across the round trip.** Step 4 resets to the level deliberately. Coming
  back INTO the template the author left is a feature on top of `PrefabModeStack`, and it needs an
  answer for a template deleted by nothing (the level cannot change while the game is running, but
  the stack is still a session concept) — a separate item.
- **The selection itself.** `SelectionService` is scope state and comes back empty; that is an
  ordinary consequence of a new scope and is not what the item reported.
- **`DegradedSavePolicy`.** A level opened degraded comes back not-degraded through the round trip,
  because `_degraded` is scope state and only `EditorService.OpenLevel` seeds it. That is a real
  defect of the same shape and a different surface (it decides whether a save may overwrite), so it
  gets its own item rather than riding here.
- **The editor's camera transform.** `EditorCameraService.Start` re-applies
  `CameraMath.DefaultCameraTransform` on every entry, so the author's pan/zoom is lost across the
  round trip. Same shape again, same reason to keep it out: it is viewport state with its own
  owner, and restoring it is a decision about what "returning" means for the VIEW rather than for
  the clock.
