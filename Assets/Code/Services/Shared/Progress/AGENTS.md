# AGENTS.md - Assets/Code/Services/Shared/Progress

Read `Assets/Code/Services/Shared/AGENTS.md` first - it carries the mental model, the folder index and the
layer-wide conventions. This file is folder-local.


- **`Progress/BusyGateService.cs`** - ONE SLOT, and refusing is the feature. Every write path
  into a level (Save, SaveLevelAs, SaveMetaAs, Delete, LoadLevelAsync, CreateLevelAsync) used to be
  an `async void` with no re-entrancy guard, so two Ctrl+S in a row started two concurrent
  `File.WriteAllBytesAsync` calls against one path. `TryEnter` returning false is what the second
  caller gets. It is still DROPPED - the author pressed the same button twice, they did not ask
  for a second save - but it is no longer **silent**: it sounds `UiSound.Error`, because no save
  and no answer is indistinguishable from a button that does not work. Its `AppAudioService`
  parameter is optional purely because two test fixtures (eleven call sites) construct this gate directly.
  The gate has to sit in the SERVICE and not only on the
  buttons: a disabled button says nothing to `ShortcutId.EditorSave` or to the command palette. It
  also ticks every spinner from one angle, so no two can drift apart on screen.
  **EVERY write takes the slot, not only the six that go through `EditorService`** - and that was
  the hole, in exactly the paths a VIEW does its own file IO from: `LevelDangerousView`'s package
  export, `BaseLevelResourceView`'s resource reimport, the four `Level*View` exports into the device
  library and `LevelMetadataView`'s logo pair all wrote while the gate stood open. A `BusyButtonView`
  over such a path greys nothing at all, since the flag it follows IS the slot.
  **`BH.Shared.Async`'s `AsyncRunner` is not a second gate and must not be read as one.** Its
  `CallAsync` CANCELS the run in flight and starts another - the right shape for the debounced
  refresh it was written for, the wrong one for a write, where a second press abandons a file
  half-written and the cancelled body runs to its end anyway (nothing links the token to the awaits
  inside it). A button wired to a runner therefore checks `IsBusy` in FRONT of it as well, since the
  runner cancels before the body's own `TryEnter` ever gets to refuse. `Shared.Tests`'
  `AsyncRunnerTests` pins those semantics; `BusyGateServiceTests` pins the composition every fixed
  write button now has - slot taken synchronously before the first await, second press dropped
  whole, the run in flight neither cancelled nor doubled.

- **`Progress/LoadingScreenService.cs`** - app-wide on purpose, and that IS the mechanism: a level
  load spans a screen swap, with the outgoing screen's whole container disposed in the middle of it,
  so no view can hold the state across it. Every `LoadingScreenView` reads it back on build, which is
  what makes the indicator survive a swap with nobody pushing it there. Sessions **nest by counting,
  not by replacing** - one player-visible operation is several nested ones in code, and replacing
  would end the screen at the first inner `Dispose`. It also TIMES what it names, since it is the only
  place that sees every transition of every load. **`BeginScreenLoad` opens on `LoadingStage
  .Unloading`**, before the outgoing screen is torn down: that teardown is the slowest part of leaving
  a run, and opening after it (as this used to) both hid the wait and left it out of every number
  reported. It is not called on boot at all - there is nothing being left there.
  **`BeginScreenLoad` also carries the CANCEL for a whole load**, and that follows from the nesting:
  the stages inside a swap (`Reading`, `Resources`, `Building`) each open a nested session and none
  brings an offer of its own, and a nested session that offers nothing leaves the outer one standing
  (`SetCancel`'s header). So the button appears once, when the swap starts, and covers everything
  until the incoming screen lowers the screen - one offer instead of one per stage.
