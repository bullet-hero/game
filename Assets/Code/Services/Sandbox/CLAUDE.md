# CLAUDE.md - Assets/Code/Services/Sandbox

`Services.Sandbox` (asmdef) - the sandbox screen: an arena the player steers in, with one folding
side panel that runs the tutorial, changes the control mode live, fires attacks and sets lives. The
player-facing description is `DocsPublic/<lang>/docs/1_game/13_sandbox.md`; the plan it was built
from is `Docs/Plans/TUTORIAL_SANDBOX_PLAN_COMPLETED.md`.

Read root `CLAUDE.md` first. This file only adds folder-local context.

## What it is made of

- **Everything it shares lives in `Services.Shared`**, and that was the point of building it: the
  arena (`Arena/` - hazards, presets, `ArenaSettings`), the swipe panel (`Utils/PanelSwipe*`), the
  tutorial's rules (`Tutorial/TutorialProgress`) and the on-screen stick and dash button
  (`Controls/OnScreenControlsView`). This assembly is only the wiring and the one view.
- **`SandboxArenaService`** - loads an empty level exactly as the menu's `BackgroundBotService` does
  and owns an `ArenaHazardField`. The difference is who fires: the panel, the tutorial, or the
  director when `Auto` is on. **`TimeScale` scales the hazards and the director only** - `PlayerTime`,
  which the avatar moves on, is unscaled, so a slowed arena is walked through at full speed.
  Lives are a LAUNCH setting (`LevelPlayerInfo.LifeCount`), so changing them re-issues the player
  info; a death refills them rather than ending anything.
- **`SandboxAvatarService`** - the menu's avatar with input on, the bot a switch and the lives ring
  counting. A death plays as in a run (despawn, then `Respawn` at the level-start spot, called by the
  arena at the bottom of its `CheckpointRamp`). No gate of its own: the panel lies over the screen's `control-surface`,
  and `ControlPointerGuard` is an allow-list, so a press on the panel never reaches a driver.
- **`SandboxTutorialService`** - a thin adapter: samples the avatar's totals, the arena's hazard
  count and a death into `TutorialProgress`, fires what a tick asks for (at its `Pace` - Dodge's
  volleys run slowed, through `SandboxArenaService.Fire`'s paced spawner), and when EVERY step has
  been passed writes `UserSettings.TutorialCompleted` and counts one completion into
  `GameStatistics.Tutorial` (`StatisticsService.AddTutorialCompletion`, once per run). Steps can be
  picked in any order from the panel's chips; a setback paints its chip red until the step passes. It runs from the start while that flag
  is unset (the state a Yes to the menu's offer leaves), when Quick Setup asked for it
  (`GameData.TutorialRequested`, a session flag spent on start), and otherwise only when started from
  the panel.
- **`SandboxCameraService`** - the optional free camera, OFF by default. It moves only the Unity camera,
  which plays nothing: the avatar is clamped to the LEVEL camera, hazards are parented to it, and
  `ControlService` already reads the real camera for the cursor (its `ViewRect`, there for the editor).
  What could fight is a gesture, so it takes only the ones steering never uses - the wheel and the
  middle button, two fingers on touch - and none over the panel (`ControlPointerGuard`). Off, back
  and leaving the screen all put the camera on the default transform again.
- **`SandboxView`** - one `ViewParent` for the whole panel; the five tabs are elements it toggles,
  not views. A mode is written for `ControlService.ActiveDevice()` - the device the player is feeling -
  and saved the way the settings screen saves one. The tutorial level is found by its builtin id
  (`cf371660-…`, kept stable by `BuiltinLevelsSettingsScriptable`) and launched as a Menu run.
  **While the tutorial runs the panel folds away** and the step is shown by `sandbox-tutorial-card`,
  top centre, `picking-mode` Ignore throughout so steering and second-finger dashes go through it.
  On every step change `FoldForTutorial` closes the panel, or opens it on the Tutorial page for the
  steps answered there (`StepNeedsPanel`: Choose-mode and Done, i.e. the tutorial level's button).
  The handle still opens it by hand at any time.

## Things that will look like mistakes

- **The pause is lifted with `PlayerService.Exit`, not `Resume`.** The sandbox's level is never
  STARTED, and `Resume` would start it (`LevelStarted`); `Exit` puts `playInframe` back and nothing
  else. `SandboxArenaService.Dispose` unpauses for the same reason - the next screen must not inherit
  a stopped inframe clock. Back opens the pause here rather than leaving.

- **`TutorialProgress` is pure and measures each step from its OWN start** (totals recorded on its first
  sample, so wandering before opening the tutorial does not count). A setback restarts that step only.
- **Only a button answers the tutorial offer** (`TutorialOfferView`): a No is persisted for good, so
  the backdrop has no close handler and Back is swallowed as the topmost window.
- **Immortal hides hits from the tutorial.** `GameCycleService` returns before raising `GameDamage`
  when `LifeCount` is 0, and the tutorial reads its hits from `GameDamage`. The panel says so; the
  sandbox opens with 3 lives for this reason.
- **`LaunchSource.Sandbox` plays the reflex bot's `MenuArena` profile** (`ReflexBotDriver.ProfileFor`):
  its hazards are inframe objects, as blind to the future as the menu's.
- **The Yes to the menu's offer does not set the flag** - only a No or finishing does - and
  `GameData.TutorialOfferShown` keeps the offer to one ask a session. See `MenuEntryPoint`.
