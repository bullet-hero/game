# AGENTS.md - `Assets/Code/Services/Shared/Controls`

Read `Assets/Code/Services/Shared/AGENTS.md` first - it carries the mental model, the folder index and the
layer-wide conventions. This file is folder-local.

The control core: `ControlService` plus four drivers, the device resolver, the pointer guard and the
cursor math - everything that turns hardware into avatar movement, and what the bot substitutes into.
The full description is `Docs/Architecture/CONTROLS.md`; the design record is
`Docs/Issues/CONTROLS_HISTORY.md` (§15 for the finer facts the code points at).

## Mental model

- **`ControlService` is the front door and a ROOT-lifetime singleton** (`RootScope`, not per screen) -
  the leading device must survive a screen swap. Nothing above it reaches a driver directly.
- **Every active driver is sampled every frame; exactly one steers, ALL may dash** (`GetInput` ORs the
  dash). A dash never counts as use (`ControlSample.HasInput`).
- **`ControlDeviceResolver` is recency**, `InputPlatformRules.GetDefaultPriority` only for the first
  frame and a tie; three gates - Active, Permitted (`InputPlatformRules`), Present
  (`IControlDriver.IsPresent`, every frame). No priority list, no manual pin.

## Invariants

- **`IControlDriver` is tiny and reads `ControlContextData` and nothing else** - no `GameData`, no
  `LevelPlayer`, no scope service; that is what lets the game and the editor preview share drivers.
- **`ControlSample` leaves unused fields at ZERO** - never invent a cursor for `Direction` mode.
- **`ControlInputMath` is the one place screen pixels become camera coordinates** (y up, letterbox).
- **`ControlPointerGuard` is an ALLOW-LIST** marked in UXML; a held gesture asks it ONCE, at the press
  (`KeyboardMouseDriver.IsSteering`, `TouchscreenDriver.MoveBeganOverUi`).
- **A second finger while one steers belongs to the dash** - `ControlService` swallows its UI gesture
  while `TouchscreenDriver.HoldsSteeringFinger`.
- **`CursorDamageGate` answers all three damage stages**, pointer devices only; a held cursor is left
  alone, grabbing it ends the suppression.
- **`OnScreenLayout` is the one copy of the on-screen arithmetic**, shared by driver and view.
- **The mouse's dash (`KeyboardMouseControlsSettings.DashButton`) is in-game only** -
  `HoldButtonOverride`, set only by `EditorAvatarService`, is how the driver knows.
- **The gyro has no calibration, by design** (`GyroTiltMath`, flat = rest); screen rotation is the
  Input System's (`compensateForScreenOrientation`) - never rotate twice.
- **Gamepad buttons are fixed** (`GamepadDriver.DashButtons`); `ControlBindings` reads masks by
  POSITION; edges via `WasPressedThisFrame`.
- **`InterfaceDeviceTracker` is NOT the control core** - it answers who drives the INTERFACE.
- **Only the mouse runs without focus** (`MouseBackgroundInput`, desktop players) - never `IgnoreFocus`, never
  a layout override on `Mouse` (it crashes the player).

## Docs

- `Docs/Architecture/CONTROLS.md` - the four devices and three modes, service, resolver, drivers,
  pointer guard, cursor, the mouse's dash, the player-facing surface.
- `Docs/Issues/CONTROLS_HISTORY.md` - the rewrite, the generation-2 rework, per-driver facts.
- `Docs/Editor/PREVIEW_AVATAR.md` - what the editor's preview avatar claims from the core.
