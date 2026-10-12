# The control core

Split out of `Assets/Code/Services/Shared/Controls/CLAUDE.md`, which keeps the summary and links here.

Everything that turns hardware into avatar movement, `Services.Shared/Controls`: `ControlService`
plus four drivers, the device resolver, the pointer guard and the cursor math. It is the biggest thing
in `Services.Shared`. `ControlService` is the front door - everything above it (the avatar services,
the on-screen controls, the settings screen) asks that one type, and everything below it (four
drivers, the resolver, the cursor math) is reached from nowhere else. This is the subsystem the bot
substitutes into (`Docs/Bots/README.md` §3), so its shape matters to more than the settings screen.

`Docs/Issues/CONTROLS_HISTORY.md` is the design record (§14 the generation-2 rework, §15 the finer
facts the code points at). What the avatar receives is `AvatarInput` (`AVATAR_RENDERING.md`); the
damage stages are `AVATAR_MOVEMENT.md`; the editor's claims on the core are
`Docs/Editor/PREVIEW_AVATAR.md`.

## Service and resolver

- **`ControlService` is a ROOT-lifetime singleton** (registered in `RootScope`, not per screen),
  unlike almost everything else in `Services.Shared`, because which device was used most recently has
  to survive a screen swap (a pad used in the menu must still be leading when the level starts). The
  gyro has no calibration to keep (see "Drivers").
- **Every active driver is sampled every frame; exactly one of them steers, and ALL of them may
  dash.** Sampling all of them is what makes hot switching work with no menu; steering with one is
  what stops two modes from fighting over one avatar - `Absolute` and `Direction` are not values that
  can be summed. A dash is an edge with no mode, so `ControlService.GetInput` ORs it over every
  eligible sample: a pad button dashes while the mouse steers. **A dash never counts as use**
  (`ControlSample.HasInput`), or that press would hand steering to a stick resting at zero and stop the
  avatar inside its own dash.
- **`ControlDeviceResolver` is recency, with the platform's order as the only fallback.** There is no
  player priority list and no manual pin (both removed at user-settings generation 2 - they were what
  players found hardest in the Controls tab): the leader is the device that last reported real input,
  and `InputPlatformRules.GetDefaultPriority` decides only the first frame and a tie. A switch lands on
  the frame a device reports real input, measured on `ControlSample.HasInput` - an untouched pad
  reporting zeroes never counts as used, so there is nothing left for a debounce to protect. Three
  gates, all required: **Active** (the player's own checkbox), **Permitted** (this platform, `Core`'s
  `InputPlatformRules`) and **Present** (the hardware right now, `IControlDriver.IsPresent`, asked
  every frame since a pad is unplugged mid-level).

## Drivers and samples

- **`IControlDriver` is deliberately tiny**: read hardware, report a normalized `ControlSample`. It
  decides nothing about who is in charge, owns no cursor, and never touches the avatar. Four of them,
  one per `ControlDevice` - `KeyboardMouseDriver`, `TouchscreenDriver`, `GamepadDriver`,
  `DeviceGyroDriver` (the SDK's own enum records why a gamepad is ONE device and not three).
- **A driver reads `ControlContextData` and nothing else** - no `GameData`, no `LevelPlayer`, no
  scope-local service. That is what lets the same four drivers serve the game screen and the editor's
  preview avatar without either knowing about the other, and what makes a driver testable by handing
  it a struct.
- **`ControlSample` leaves the fields its mode does not use at ZERO** rather than filling them with a
  plausible conversion: a driver in `Direction` mode has no cursor, and inventing one would make "is
  there a cursor" answerable two different ways.
- **`ControlBindings` reads the SDK's masks by POSITION, not by symbol** - South, not Cross or A - so
  a player switching pad brands keeps the binding and only the glyph changes. Edges use
  `WasPressedThisFrame`: a dash is an edge, and reading the level would re-fire it every held frame.
- **A gamepad's buttons are fixed**: every button but Start and Select dashes
  (`GamepadDriver.DashButtons`), Start toggles the pause (`Services.Game`'s `GameView`), and the game
  screen ignores a pad's Cancel, which resolves to East - a dash in play, Back again inside the pause
  window.
- **The gyro has no calibration, and that is the fix, not a missing feature.** `GyroTiltMath` reads
  gravity against the phone lying FLAT, screen up; a calibrate-on-start/recalibrate/stored-centre trio
  made "centre" mean however the phone was held at some earlier moment, which players read as a broken
  sensor. Sensitivity 1 is full deflection at `ControlsRules.DefaultTiltAngle` (20°). Screen rotation
  is the Input System's job (`compensateForScreenOrientation`, warned about once if off) - rotating
  again here would rotate twice. There is no angular-velocity Relative mode (no absolute up, drifts).

## Pointers, cursor and UI

- **`ControlInputMath` is the one place screen pixels become camera coordinates.** Two conventions
  meet: the Input System reports pointers in SCREEN pixels with y up, while the camera occupies only
  `camera.rect` of that screen (`GameCameraService` letterboxes to the level's authored aspect every
  frame). A driver that skips either step is off by the bars, upside down, or both.
- **`ControlPointerGuard` is an ALLOW-LIST, not a deny-list.** A press that lands on the UI belongs to
  the UI, and nothing in the input stack says so on its own - a driver reads the mouse one layer below
  UI Toolkit, so the click opening the pause menu would also walk the avatar onto the button. A
  deny-list has to name what counts as interactive and is wrong somewhere (the editor's timelines take
  drags without being focusable); an allow-list is told once per screen where the game is, and
  everything laid on top blocks by being on top. The surface is marked in UXML.
  **A held gesture asks it ONCE, where the press began**, and keeps the answer until release -
  `KeyboardMouseDriver.IsSteering` for a held button, `TouchscreenDriver.MoveBeganOverUi` for the move
  finger (keyed by `touchId`). Asking every frame dropped steering while a drag crossed the pause
  button, and the pause glyph sits in a corner of both the game and the sandbox.
- **A second finger while the first one steers belongs to the dash, not to the UI.** The touch driver
  dashes on it regardless of what it lands on (it reads below UI Toolkit); the other half is
  `ControlService`'s trickle-down handlers on the screen root, which swallow every OTHER touch
  pointer's whole gesture (down, move, up, click) while `TouchscreenDriver.HoldsSteeringFinger` is
  true. Without it a thumb reaching for a dash over the sandbox's open panel pressed a chip instead.
  Gated like the mouse's dash button - not while a hold-button override is set (the editor) - and on
  `_steeredFrame`, so a paused game's window still takes a tap from a second finger.
- **What letting go does is per pointer device**: `CursorReturn` on the mouse (default on - release
  stops) and on the touchscreen (default off - the cursor stays and the avatar walks on to it; only a
  hit moves it). `ControlService.RestCursor`; a stick or a tilt always stops.
- **`CursorDamageGate` answers all three damage stages** (`Docs/Architecture/AVATAR_MOVEMENT.md`),
  because the one thing a player cannot do during the knockback is steer, and a cursor left drawn there is a target the
  avatar is visibly refusing to chase. A cursor the player is HOLDING is left alone; one they are not
  is hidden and comes back **under the avatar** wherever the knockback carried it; and grabbing the
  cursor at any point ends the suppression at once - an explicit gesture outranks a state this type
  inferred. Pointer devices only.
- **A level that takes control away blocks the core, not just the avatar** (`GetInput(..., blocked)`,
  from `AvatarController.TakesControl`: Controls track off or the avatar hidden). The drivers are still
  sampled, so they see every press begin, but nothing steers, nothing dashes and the cursor is dropped.
  A press or a finger that BEGINS while blocked is dead until released (`ControlContextData
  .SteeringBlocked`, the same latch as a press on the UI), so the OS arrow is not hidden and nothing is
  grabbed; a hold begun before the block steers again once it lifts.
- **`OnScreenLayout` is shared by the touch driver and the view that draws the controls**, on purpose:
  two copies of that arithmetic means a button a player can see but not press, or the reverse, and
  neither is visible in a screenshot. Sizes (and the edge `Margin`) are a fraction of the SHORT axis, so a
  thumb-sized control stays thumb-sized from 4:3 to 21:9 and survives portrait; in landscape the short
  axis IS the height, so every landscape layout computes exactly what a height fraction did
  (`OnScreenLayoutTests`; the portrait numbers are `CONTROLS_HISTORY.md` §15).

## The mouse's dash button

- **The mouse alone is a complete controller**, and that is what
  `KeyboardMouseControlsSettings.DashButton` is for: the hold button steers and this one dashes
  (default right), so the keyboard is optional rather than required. It is read in ALL THREE modes,
  including WASD, and gated on the UI exactly like steering is - a click on the pause button may not
  also spend a dash. `MouseButton.None` unbinds it; nothing excludes it from equalling `HoldButton`,
  since a press is an edge and a hold is a level.
- **That dash is IN-GAME ONLY, and `HoldButtonOverride` is how the driver knows.** A screen that moved
  steering onto another button owns the mouse - the level editor steers its preview avatar with the
  secondary button and opens its row menus with it - so a dash there fires on presses meant for
  something else. The driver never learns which screen is up; the override already IS that fact, and
  it is set by exactly one caller (`EditorAvatarService`).

## Input without focus

- **The mouse keeps running while the window has no focus; nothing else does.** Windows, macOS and X11
  send the wheel and hover to the window under the cursor whether it is focused or not, and every desktop
  app answers them. The Input System's default `BackgroundBehavior.ResetAndDisableNonBackgroundDevices`
  disables every device not marked `canRunInBackground` on focus loss and drops its events, so the wheel
  over an unfocused game window zoomed nothing and scrolled nothing (measured on a Windows player
  2026-10-12: a posted `WM_MOUSEWHEEL` left the viewport camera untouched).
- **`MouseBackgroundInput` turns the mouse straight back on**: it listens to `InputSystem.onDeviceChange`
  and answers a mouse `Disabled` while `Application.isFocused` is false with `InputSystem.EnableDevice`,
  which clears the background flag and re-enables the device in the runtime. Desktop players only. Not
  `BackgroundBehavior.IgnoreFocus`: that keeps keyboards and pads live too, and a pad used in another game
  would steer this one. The editor routes pointers by Game View focus itself
  (`editorInputBehaviorInPlayMode`), so the editor is untouched.
- **Never a layout override on `Mouse`** (refuted 2026-10-12, Input System 1.20.0): an override drops the
  precompiled `FastMouse`, `InputManager.RecreateDevice` rebuilds the device as a plain `Mouse` and copies
  the old device's `HasEventMerger` flag onto it, and the player throws `InvalidCastException: Mouse to
  IEventMerger` on mouse events. The editor never runs the player-only code, so no EditMode test sees it.
- **What the player log and a build must show**: the line `[MouseBackgroundInput] 'Mouse' kept running
  without focus: True` after the first focus loss, no `InvalidCastException`, the wheel zooming the editor
  viewport and scrolling the timeline with the window unfocused, and a click in ANOTHER window lying over
  the game window never pressing the game's button underneath it.

## Not the control core

- **`InterfaceDeviceTracker` is in this folder but is NOT part of the control core.** It answers which
  device is driving the INTERFACE - a pad switched off for steering still moves a menu, and in the menu
  the avatar is driven by a bot - and it is pure: `Services.Root`'s `InterfaceDeviceService` samples
  the devices and this decides which switches are worth announcing. The first answer of a session
  never is (`Tests/InterfaceDeviceTrackerTests`).
- **The player-facing surface** is `Services.Root`'s `Controls*View` set (seven views, one foldout per
  device, registered once in `RootScope`); the authored model is the SDK's `ControlsSettings`.
