# CONTROLS_HISTORY

> **Status:** built and shipped, 2026-08-14, with five deviations named in section 0.

Design record for the rewrite of the gameplay control core, written 2026-08-14 so the work can be
picked up in a fresh session without redoing the exploration or re-asking the author.

## 0. Status - implemented 2026-08-14, with five deviations

The design below shipped in full: SDK settings tree, platform rules, the six drivers, the resolver,
`AvatarInput`, the in-world cursor, the Controls UI, and the on-screen controls that replaced the
temporary touch layer. Five things differ from what is written further down, and each is deliberate:

1. **`UserSettings`' generation is NOT bumped.** The plan said to bump without a migration, but
   `VersionedTypeRegistry.UpgradeToLatest` throws when a step is missing, so every existing
   `settings.json` would fail to load. Removing `ClassicControlsType` needs no bump at all - the
   contract is `MemberSerialization.OptIn`, so an unknown key is skipped on read.
2. **Static device capability lives in the SDK, not in the settings tree.** `Models/Controls/
   ControlDeviceInfo` + `ControlDeviceCatalog` state which modes a device implements and which scenes
   modes it implements. It is never serialized. (It also carried which scenes a device may drive; that
   half went with the context abstraction below.)
3. **Platform defaults are code, not a `ScriptableObject`.** `Core`'s `InputPlatformRules` owns the
   permitted mask, the priority order, the default mode and the default activity, plus
   `BuildDefaultControls(PlatformKind)` - which is what `RootEntryPoint` writes when there is no
   settings file, and what it restores when the file has no active device left. An asset could fail to
   load; the very first settings file cannot wait for one.
4. **One leading device per scene**, resolved every frame while every active driver is still sampled.
   The Controls tab shows the result read-only, per scene, since the priority list plus four gates is
   otherwise impossible for a player to reason about.
5. **No separate Controls screen.** Everything lives inside the existing Settings screen's Controls tab
   (`ControlsSettingsValues`, `SettingsValues`' sibling), so there is one settings screen rather than a
   screen that opens another. The General tab also gained "Open Game Folder", revealing the directory
   `settings.json` and every save sits in (`PathUtils.GetSaveRootDirectoryInfo`).

Three things from the design below did not survive review and are gone: `Common.SwitchCooldown` (a switch
is only ever triggered by real input - recency is measured on `ControlSample.HasInput`, so an untouched pad
reporting zeroes never counts as used and there was nothing left to debounce), the whole
**game/menu/editor context abstraction** (`ControlContext`, each device's `Capability`, the per-device
`Contexts` setting and the three gates it made - these settings steer the AVATAR, and the menu and the level
editor drive themselves through their own pointer/focus/shortcut handling without ever consulting this
tree), and with it the "Active now" readout's three rows, now one.

**The matrix shipped as FOUR devices, not six.** `GamepadTouchpad` and `GamepadGyro` were built exactly
as designed, could not be made present on any platform (§12: the Input System exposes neither a pad's
touchpad position nor its gyro on any layout it ships), and were then removed outright along with the
per-brand layer they needed - `GamepadBrand`/`GamepadGlyphStyle` and the `GamepadShared` group with them,
since detecting a brand meant reasoning about DualShock/XInput/Switch layouts rather than about a
`Gamepad`. Everything gamepad-shaped now goes through the Input System's own `Gamepad`, and the pad's
dash buttons live on `GamepadControlsSettings` where the shared block used to hold them. The phone's own
`DeviceGyro` stays: that sensor is genuinely readable.

`Assets/Code/Services/Shared/Tests/` shipped behind `BH_SERVICES_SHARED_TESTS` until the author added
`Services.Shared.Tests.asmdef` (Rule 5); both the guard and the wait are gone, so `BH.Services.Shared`
joins the default run listed in §13.

### 0.1 What playing it changed, 2026-08-14

What the suite and the design both missed, and what only playing it could have exposed. Each item
supersedes what is written further down:

1. **An idle frame is not a measured zero.** A driver that is alive but has nothing to read returns
   `ControlSample.Idle`, whose payload fields are all zero - and a zero in `Absolute` mode *is* the
   centre of the camera, so releasing the hold button teleported the cursor to (0, 0) and dragged the
   avatar after it. `ControlSample.HasPayload` now separates the two, and `ControlService.RestCursor`
   decides what an idle frame does with the cursor - a **player** decision, not a fix, so it is
   `Common.CursorReturn` (default **off**): the cursor holds its place and the avatar finishes walking
   to it (steering by pointing), or it snaps back onto the avatar so letting go stops it dead (steering
   by dragging).
   **Superseded 2026-09-28, after 1.0.0:** playtesting read the default as a bug - a player lets go
   of the button or lifts the finger to stop, and the avatar kept walking. The switch was removed
   rather than flipped (user-settings generation 2, `ControlsSettingsV1` is the frozen shape and
   `UserSettingsV1ToV2` drops the key): an idle pointer frame now always returns the cursor onto the
   avatar, which is what a hit already did. Flipping only the default would have left every 1.0.0
   file that wrote `false` drifting.
   **Reversed the same day, still inside the unreleased generation 2:** the hard stop was right for a
   mouse and wrong for a finger, which lifts to reposition far more often than to stop. The switch
   came back PER DEVICE - `KeyboardMouseControlsSettings.CursorReturn` (default on) and
   `TouchscreenControlsSettings.CursorReturn` (default off); off is the generation-1 behaviour, where
   only a hit moves the cursor. `UserSettingsV1ToV2` carries a 1.0.0 `true` into both and lets a
   `false` (the old default) take each device's own default; both pointer groups are frozen as
   `V1` snapshots for it. A stick or a tilt keeps the hard stop.
2. **The cursor is clamped by the AVATAR's radius, not by zero** (§8's `ResolveCursor` said no
   radius). The avatar's own camera clamp keeps it one radius inside the edge, so a cursor allowed all
   the way to the edge is a target it can never reach - it presses into its own clamp for as long as
   the cursor sits there. Same `CollisionUtils.ClampCircleInRect` call, same rect, now the same
   radius, threaded through `GetInput(avatarPosition, cursorRadius)` from
   `AvatarController.CollisionRadius`. This is the camera clamp, not collision: the cursor has no
   hitbox.
3. **Relative mode never touches the OS cursor.** `LockSystemCursor` (§5) is **removed** - the setting,
   its `Names` key, its UI row and the driver's `Cursor.lockState`/`Cursor.visible` code. Relative is
   Absolute with the mouse's delta instead of its position: the player pushes the in-world cursor with
   the OS one, which stays visible and usable for the pause button and every menu. Removing it needs no
   generation bump for the same reason `ClassicControlsType` didn't (§0.1): `MemberSerialization
   .OptIn` skips an unknown key on read. The cost is accepted, not overlooked - the OS pointer stops at
   the screen edge and reports no further delta, so the in-world cursor stops with it, which is the very
   thing §8's original note said the lock existed to avoid. "Like Absolute" is taken literally, so
   `AbsoluteRequireHold` is now `RequireHold` and gates BOTH cursor modes (the JSON key was already
   `require_hold`, so nothing on disk moved): without it a Relative player drags the avatar around
   every time they reach for the pause button, which is what the hold exists to prevent in the other
   mode. **And the movement is a difference of two POSITIONS, not `Mouse.delta`** - delta is the raw
   device movement, while the OS decides what the arrow does with it (acceleration, pointer speed,
   per-monitor DPI), so a delta-driven cursor drifts away from the arrow at exactly the rate those
   settings say and no `Sensitivity` number corrects it. Reading positions is only safe because nothing
   captures the cursor any more - that is what the original note in §8 was protecting against.
4. **The editor's camera pans on the RIGHT and MIDDLE mouse buttons.** *(Superseded by item 19 - the
   two buttons are swapped now, and the mechanism that made the swap possible is described there.)*
   The left one now steers the
   preview avatar (Absolute mode holds a button, and the driver reads the mouse with no idea the editor
   exists), so a left drag would have panned the viewport and moved the avatar at once.
   `EditorInputCameraView.Entry` gained `Pans`/`Interacts`/`Selects`, assigned once per gesture: on a
   mouse the left button keeps only the `OnPointerDown/Move/Up` stream (gizmo drags - the one thing that
   has to happen under the same press as steering), the right one pans when dragged and fires `OnClick`
   when it did not, and the middle one pans. A touch or pen keeps all three, since a phone has no second
   button. "Did not drag" is a tolerance (`ClickTolerance`, 8 panel units) rather than `IsDragging`,
   which any single pixel sets - the button that selects is also the button that pans, so a click that
   twitched has to still read as a click.

   The left button then has to be shared between two things that both want it held, and the camera's
   own `ClaimPointer` cannot help the avatar, which reads the mouse straight off the Input System:
   `GizmosInputService.IsDragging` is public for exactly this, and `EditorAvatarService.AllowInput`
   denies input while a handle is being dragged. Without it, dragging a gizmo also walked the avatar
   across the level.
5. **A pointer resolves against the REAL camera, and only the clamp against the level one.**
   `ControlService` had one `CameraRect` (the level camera) doing both jobs, which is right in the game
   and wrong everywhere else: the editor pans and zooms the actual Unity camera freely, so a sample
   normalized to what the player is looking at resolved to wherever the *level* camera happened to be
   pointing - nowhere near the mouse. It is now two properties. `ViewRect` is built from the real
   camera (`position`, `eulerAngles.z`, `GetCameraSize()`) and is what Absolute remaps into and what
   Relative's delta is scaled by, so both modes are world coordinates the pointer actually sits on, and
   a zoomed-out editor view moves the cursor further per pixel exactly as it should. `ClampRect` stays
   the level camera - the avatar is bounded by it (`BaseAvatarService.ClampToCameraView`), so a cursor
   outside it is a target that can never be reached. In the game the two coincide; the only cost is
   that the real camera is written by `GameCameraService.Tick`, so a cursor reads it one frame late
   while the camera itself is moving.
6. **Space stays a dash key, and the editor CLAIMS it.** `DashKeys` still ships as `Space | Shift` -
   Space is the key players arrive with, and dropping it because of one screen taxes every player for
   a conflict that exists in exactly one place. The conflict is resolved where it lives instead:
   `ControlService.ClaimKeys`/`ReleaseKeys` marks keys as belonging to the current screen (threaded to
   drivers as `ControlContextData.ClaimedKeys`, subtracted from `DashKeys` before they are read), and
   `EditorAvatarService` claims `Space` for as long as the editor scope is up. The player's own
   binding never changes, and nothing has to be re-ticked after visiting the editor.
7. **Arriving is a snap, and "was this device used" is movement.** Two separate causes of the same
   symptom - an avatar twitching in place under a held, motionless cursor:
   - `AvatarController` landed on its target with `position += dir * dist`, whose float residue is the
     same order as the "is any distance left" test right below it, so `nextMove` flipped every frame and
     the squish spring, the eye tween and the move trail all restarted with it. It now assigns the
     target outright once the remaining distance fits inside one step.
   - `ControlSample.HasInput` counted a non-zero **Absolute** payload as intent. A position is a state,
     not an act: a mouse anywhere but the exact centre of the screen and a stick resting a hair outside
     its dead zone both reported "just used" forever, so two devices traded the lead frame by frame and
     dragged the avatar between two cursors. Absolute intent is now MOVEMENT of that position, measured
     against the previous frame in `ControlService.EnsureSampled` with a noise threshold.
8. **A pointer press that lands on the UI belongs to the UI.** A driver reads the mouse one layer below
   UI Toolkit, so clicking the pause button also put the cursor on the pause button and walked the
   avatar there. `ControlPointerGuard` asks the live screen's panel what is under the pointer, and the
   question is an **allow-list**: steering is on only while the pointer is on the one element the game
   is played through, marked in UXML with `control-surface` (`input-camera` in the editor, `game-screen`
   in the game) and falling back to the document root for a screen that marks nothing.
   `RootChildService` hands the root over, since it is the one place every screen's document passes
   through. A deny-list was tried first and is the wrong shape: it has to name what counts as
   interactive, every answer is a UI Toolkit implementation detail (a `Button`'s `focusable` flag) and
   every miss is a hole (the editor's timelines take drags without being focusable). An allow-list only
   has to be told where the game is, and anything that covers it - panel, modal, menu, dropdown - blocks
   by being on top.

   The pointer is converted into panel space by hand (`ControlPointerGuard.TryScreenToPanel`) rather
   than through `RuntimePanelUtils.ScreenToPanel`: an Input-style screen position has its origin at the
   bottom-left and a panel position at the top-left, that helper does not say which one it wants, and
   getting it wrong mirrors the entire screen. It shipped mirrored once - the bottom timeline panel read
   as a phantom panel of the same height along the TOP, the toolbar registered only while the pointer
   was near the bottom, and a band across the middle behaved correctly because it is its own mirror
   image. The panel's size comes from its root layout, so every `PanelSettings` scale mode lands on the
   numbers the elements were laid out with.
9. **The OS cursor can hide while steering, per mode.** `HideCursorAbsolute` (default **on**) and
   `HideCursorRelative` (default **off**): Absolute puts the avatar where the arrow is, so the arrow
   duplicates the in-world cursor drawn over it, while Relative moves the in-world cursor BY the arrow
   and hiding it costs the player the thing they are pushing with. Visibility only, never `lockState` -
   the arrow is back the instant the button is up (see item 3 for why nothing captures it).
10. **A gamepad's A button no longer toggles play/pause.** The `Space` action carried a
    `<Gamepad>/buttonSouth` binding, and the editor binds Space to play/pause, so the pad's dash button
    also stopped playback. The binding is gone from `InputSystem_Actions.inputactions`, and
    `EditorView.OnSpacePerformed` additionally refuses anything that is not a `Keyboard` - the asset can
    be re-bound by anyone, the editor's own shortcut cannot.
11. **A stick resolves against the play field, not the view.** See item 5 for the pointer half: a
    normalized deflection has no place on the screen, so "centre" for it is the level camera's centre.
    Resolving it against the view meant a released stick parked the cursor in the middle of whatever a
    panned-away editor happened to be showing.
12. **"Last used" is asked about the GAME, not about the app.** Recency used to be recorded inside
    `EnsureSampled`, which runs for two different reasons and only one of them is the player playing -
    the settings screen's own readout asks `ActiveDevice()` every frame, so the mouse that navigated to
    that screen was always the answer it showed. Reporting moved into `ReportUsage`, called from
    `GetInput` alone: a device counts as used when it was read for STEERING an avatar, which is what
    "Active now" is asked to mean. A menu, a settings tab and a paused game report nothing at all.
13. **An arrival radius, not just an arrival snap.** The snap fixed a float residue; it could not fix a
    target that genuinely moves by a hair - stick noise, a re-clamp against a moving camera, a pointer
    resting between two pixels - and chasing that produced the same twitch, since `nextMove` was true
    every frame and the squish spring, the eye tween and the move trail restart on it.
    `AvatarController.ArrivedDistance` (0.01 world units, against an avatar ~0.5 across) is the radius
    inside which the avatar IS on its cursor: no direction, no movement, nothing animating. A knockback
    still moves, because it sets a direction of its own.
14. **A held cursor is re-clamped every frame**, not replayed as stored: the level camera moves and the
    avatar's radius is animated, so a target that was legal when the gesture ended can be outside the
    allowed region a second later - and then the avatar walks to it, the service's own clamp pushes it
    back, and the two fight frame by frame.
15. **The pad reads its sticks UNPROCESSED, and `MotionStick.Both` is the default.** `ReadValue()`
    applies the layout's own `stickDeadzone` first, which stacks with the player's `DeadZone` and
    rescales what it passes through, so the number this driver shapes was not the number the stick
    reported. `Both` (a new `0`, with `Left`/`Right` renumbered and no migration - a settings file is
    local device state) reads whichever stick is pushed further, never their sum, so two half-pushed
    sticks cannot add up to a third direction. The pad also carries its own
    `ControlsRules.DefaultGamepadSensitivity` of 2: a stick is a rate, and one camera per second reads
    as sluggish next to a mouse.
16. **The group-transform sweep goes deep, and runs on every click.** Clearing the hint on ScrollViews
    alone left a dropdown menu's own containers grouped, so the menu kept the stencil path and kept
    drawing nothing - laid out, clickable, invisible. `ClearGroupTransformsDeep` walks
    `hierarchy.Children()` (the content view skips a ScrollView's viewport and scrollers, which is where
    a clip lives) and clears the bit on every element. `PanelClipFix` no longer guesses which controls
    open popups either: it sweeps whatever the panel holds beside the current screen, on pointer down
    and pointer up alike, which is nothing at all on almost every click.
    **Superseded, and the whole entry was treating a symptom**: the hint was never the cause, and no
    sweep could win reliably (a `ScrollView` re-applies it, and a rounded corner picks the stencil path
    regardless of any hint) - which is why the same dropdowns worked or broke seemingly at random. The
    real cause is that UI Toolkit's rendering is broken in the presence of URP post-processing, Bloom
    most sharply, and that NEITHER way of drawing a screen-space overlay panel survives it: drawn by URP
    the stencil masks do not work, drawn by the engine instead Bloom scales the whole UI into a corner by
    its `Downscale` factor. Five attempts at restoring or clearing pipeline state all failed (they are
    listed in the composite feature's header). The UI now renders into its own render texture with its
    own depth-stencil, composited over the finished frame: `Services.Root`'s `OverlayUIPanelService` +
    `Shared/Rendering/OverlayUICompositeFeature.cs`. Both `PanelClipFix` and the
    `ClearGroupTransform*` helpers are deleted.
17. **The cursor exists only while something steers with it.** `HasCursor` was a stored flag, and a
    stored flag outlives what set it: toggling the editor's preview avatar off, or a level ending and
    the game's avatar being destroyed, left the cursor drawn alone over a level with no player in it -
    neither path is obliged to tell `ControlService` anything. It is now a per-frame answer (did an
    avatar ask for input in the last frame or two), which no new teardown path can forget. "Last frame
    or two" rather than "this frame": `InframeCursorService` draws from `Tick` and the avatar services
    steer from `LevelSimulated`, and VContainer does not order those two.
18. **A cursor dash keeps the direction it was launched with.** Skipping the step clamp during a dash
   (§8) was not enough on its own: the direction was still recomputed as "towards the cursor" every
   frame, so the dash reversed the moment it overshot and spent the rest of `dashTime` oscillating
   around a point the avatar was already standing on - covering nothing, which is why a cursor player
   moved at walking speed with no burst at all. `AvatarController` latches `_dashDirection` in
   `Dash()` and drives the whole dash along it, exactly as a held WASD direction does. The
   consequence is a real one and intended: a dash under a follow-cursor overshoots by
   `dashSpeed * dashTime` minus the gap and then walks back to the pointer, because the pointer is
   still where the hand left it.
19. **The editor's two mouse buttons are swapped, 2026-08-15 - the primary one is the AUTHOR's.**
    Item 4 solved the collision by giving the left button to whichever side could not be moved, and the
    avatar could not be moved, so the author got the right one. That is backwards for a tool: panning,
    selecting and grabbing a handle are what the editor is *for*, they are done thousands of times per
    session, and every editor a level author has ever used puts them on the primary button. Steering a
    preview avatar is the occasional thing. So the left button now does all three
    (`Entry.Pans`/`Interacts`/`Selects` are all "left mouse or any touch/pen", middle still pans) and
    steering moved to the right one.

    Steering could be moved at all only because the driver stopped being the one that decides.
    `ControlService.OverrideHoldButton`/`ClearHoldButtonOverride` is the mouse-button counterpart of
    item 6's `ClaimKeys` (threaded to drivers as `ControlContextData.HoldButtonOverride`, read by
    `KeyboardMouseDriver` for both the hold and the double-click-to-dash), and `EditorAvatarService`
    sets it for as long as the editor scope is up. It **moves** rather than removes, unlike a claimed
    key: a claimed dash key leaves the player their other dash keys, while the hold button is the only
    way Absolute mode steers at all. It is not a settings write either - the authored button is what the
    game screen keeps using, and a screen-scoped override must never reach the save file or the settings
    screen showing it.

    One consequence had to be handled explicitly: every mouse button shares ONE `pointerId`, so
    `EditorInputCameraView` now drops a press it has no role for *before* it becomes an entry. Left as
    it was, holding the steering button would have made the next real press read as "PointerId already
    in entries" and do nothing - silently disabling panning, selecting and gizmos for as long as the
    avatar was being driven. The same reason moves that check ahead of the duplicate check and makes a
    role-less pointer-up a silent return: pressing the steering button while already panning is an
    ordinary two-handed gesture, not something to warn about.

    `GizmosInputService.IsDragging`/`EditorAvatarService.AllowInput` (item 4's second half) is **kept**,
    with a different justification: the two no longer fight over one press, but a handle drag is an
    authoring gesture and an avatar wandering off mid-drag because the other button happened to be down
    is never what was asked for.

## 1. Why

All avatar control today is a single direction vector:

```
KeybindingsService.MoveDirection (normalized Vector2)
  -> BaseAvatarService.GetDirection()
  -> AvatarController.UpdateAvatar(float2 direction)
  -> RunData.avatarPosition += dir * speed * dt
```

There is no cursor-driven control of any kind. Touch is a placeholder - `KeybindingsService`'s
`VirtualMoveDirection`/`VirtualSpace` layer plus `TouchControlsView`/`TouchJoystickView` - marked
`// TODO temporary` in five places, and unconditionally visible on every platform.
`ControlsSettings.ClassicControlsType {Keyboard, Mouse}` is persisted and bound in the settings UI
but **has no consumer in gameplay at all**. There are no per-platform control defaults; the only
platform split anywhere in the runtime is `LevelPlayerSettings.Profile`.

The goal is a control core where **N input sources x three modes** is a uniform matrix, every
combination exists on every platform, each platform ships its own defaults, and the player can
retune all of it.

## 2. Decisions the author already made

Recorded verbatim in intent so a later session does not re-litigate them:

- **Follow model is chase, not snap.** The avatar moves toward the cursor at the existing
  `moveSpeed`; it lags behind a fast mouse. The cursor is a separate entity from the avatar.
- **Dash direction in cursor modes is `normalize(cursor - avatar)`** at press time, falling back to
  `BHMath.GetVector(RunData.avatarAngle)` when the cursor has been reached.
- **Devices lead the layout**, in a priority-ordered list, each with an active checkbox, and at
  least one must stay active.
- **Device selection is an enum defaulting to `Auto`**, with a manual override.
- **The cursor is a real inframe object in world space**, like the avatar - not a UI overlay.
- **Each device gets its own mode enum**, for safety: an unsupported mode must be unrepresentable,
  and a device must be able to drop a mode or add a unique one without touching the others.
- **Each device declares which contexts it may drive** (game / editor / menu). Many of these methods
  are gameplay-only. Mouse and touch always work because the UI itself demands them; gamepad UI
  navigation is intended but not yet built.
- **Gamepad brands matter.** PlayStation and Xbox have genuinely different APIs, and Chinese clones
  emulate one or the other, so brand detection needs a manual override.
- **The platform statically decides what may be used**, separately from what is present, and the
  platform set will grow beyond PC + phone.

## 3. Runtime contract

Namespace `BH.Services.Shared.Controls`:

```csharp
public enum ControlMode : byte { Absolute = 0, Relative = 1, Direction = 2 }

public readonly struct ControlSample
{
    public readonly ControlMode Mode;
    public readonly float2 Absolute;   // normalized position inside the camera rect, [-1,1]^2
    public readonly float2 Delta;      // cursor delta, same units
    public readonly float2 Direction;  // [-1,1]^2
    public readonly bool   DashPressed;
    public readonly bool   Valid;      // driver produced nothing this frame
}

public interface IControlDriver
{
    ControlDevice Device { get; }
    bool IsPresent { get; }                     // physically usable right now
    ControlSample Sample(in ControlContextData ctx);
}
```

`Direction` is the only mode without a cursor: the cursor coincides with the avatar and dash reads
`RunData.avatarAngle`.

`CursorResolver` (pure math, `Core/Utils`) turns any sample into a world-space cursor target:
`Absolute` remaps into the camera rect; `Relative` accumulates `cursor += Delta * Sensitivity`;
both results are clamped by `ControlService` (not by the resolver) through the existing
`CollisionUtils.ClampCircleInRect`, the same call the avatar already uses. `Direction` produces no cursor.

As it stands (split out of `Assets/Code/Core/Utils/AGENTS.md`): `CursorResolver` turns one frame of
device input into a WORLD-space cursor target as pure math with no engine state - which is what lets
the whole device x mode matrix be tested with nothing attached. Two spaces meet there and mixing them
up is the mistake to avoid: a sample is NORMALIZED to the camera rect (so a mouse, a stick and a tilt
arrive comparable and a level plays the same on any screen), a target is in WORLD units rotated and
scaled by the camera. Nothing in between is ever stored in pixels. Clamping the result into the
camera is deliberately NOT done inside it - the project already has one place for that
(`ClampCircleInRect`, applied by `ControlService`, since `Core` cannot call it).

## 4. Device x mode matrix

| Device | Absolute | Relative | Direction |
|---|---|---|---|
| `KeyboardMouse` | **mouse position** (PC default) | lock + delta x sens | WASD |
| `Touchscreen` | finger is the cursor | **drag delta** (mobile default) | on-screen joystick |
| `Gamepad` | stick deflection is the position | stick moves the cursor | **stick is direction** (default) |
| `DeviceGyro` | tilt angle is the position | angular velocity is delta | **tilt is direction** (default) |

The matrix is deliberately uniform. Every device genuinely supports all three, which is what lets one
driver interface cover them instead of a special case per pair. (The two gamepad-attached rows this table
used to carry - its touchpad and its gyro - are gone; see §0 and §12.)

## 5. Settings tree

Lives in `Assets/Plugins/BH.SDK` (its own submodule, Rule 4 - edit it there).

```
UserSettings.Controls : ControlsSettings
|
+-- Common : CommonControlsSettings
|   +-- Selection      : DeviceSelection {Auto, Manual}   default Auto
|   +-- ManualDevice   : ControlDevice                     Manual only
|   +-- CursorVisible  : bool
|   +-- CursorScale    : float
|   +-- CursorRecenter : bool                              cursor is born on the avatar
|
+-- Priority : ControlDevice[6]   a permutation, each exactly once; priority and UI order
|
+-- six device groups, all : BaseDeviceControlsSettings
    |   +-- Active      : bool        invariant: at least one active among Permitted
    |   +-- Sensitivity : float       Relative
    |   +-- DeadZone    : float       Absolute / Direction
    |   +-- Smoothing   : float       0 disables
    |   +-- InvertX / InvertY : bool
    |   +-- abstract ControlMode GeneralMode { get; }
    |
    +-- KeyboardMouse : KeyboardMouseControlsSettings
    |   +-- Mode                : KeyboardMouseControlMode   default Absolute
    |   +-- AbsoluteRequireHold : bool  default true - follow the cursor only while held
    |   +-- HoldButton          : MouseButton {Left, Right, Middle, Any}
    |   +-- DashOnDoubleClick   : bool
    |   +-- DoubleClickTime     : float
    |   +-- LockSystemCursor    : bool  Relative: capture and hide the OS cursor
    |   +-- DashKeys            : KeyBindingMask
    |
    +-- Touchscreen : TouchscreenControlsSettings
    |   +-- Mode               : TouchscreenControlMode   default Relative
    |   +-- FingerOffset       : float2  Absolute: keep the finger off the avatar
    |   +-- DashOnSecondFinger : bool    default true
    |   +-- DashOnDoubleTap    : bool
    |   +-- DoubleTapTime      : float
    |   +-- TapMaxTravel       : float   travel still counted as a tap
    |   +-- Handedness         : {Right, Left}   mirrors the whole on-screen layout
    |   +-- Direction only: JoystickAnchor, JoystickSize, JoystickDynamicOrigin,
    |                      DashButtonAnchor, DashButtonSize, DashButtonIcon
    |
    +-- Gamepad : GamepadControlsSettings
    |   +-- Mode          : GamepadControlMode   default Direction
    |   +-- MotionStick   : {Left, Right}
    |   +-- ResponseCurve : float
    |
    +-- (removed) GamepadTouchpad : GamepadTouchpadControlsSettings
    |   +-- Mode                : GamepadTouchpadControlMode   default Absolute
    |   +-- PositionSource      : {Auto, NativeTouchpad, RawHid, FallbackStick}
    |   +-- PadArea             : Rect
    |   +-- DashOnTouchpadClick : bool
    |
    +-- (removed) GamepadGyro : GamepadGyroControlsSettings
    |   +-- Mode              : GamepadGyroControlMode   default Relative
    |   +-- AxisMapping       : {YawPitch, RollPitch}
    |   +-- AlwaysOn          : bool
    |   +-- ActivationButtons : GamepadButtonMask   gyro only while held, the genre standard
    |   +-- RecenterButtons   : GamepadButtonMask
    |   +-- MaxTiltAngle      : float
    |
    +-- DeviceGyro : DeviceGyroControlsSettings
        +-- Mode             : DeviceGyroControlMode   default Direction
        +-- CalibrateOnStart : bool
        +-- TiltCenter       : float2
        +-- MaxTiltAngle     : float
        +-- DashSource       : {AnyScreenTap, ScreenButton}
        +-- DashButtonAnchor, DashButtonSize
```

**Per-device mode enums** are the point of the safety requirement:

```csharp
KeyboardMouseControlMode   { Absolute = 0, Relative = 1, Direction = 2 }
TouchscreenControlMode     { Absolute = 0, Relative = 1, Direction = 2 }
GamepadControlMode         { Absolute = 0, Relative = 1, Direction = 2 }
GamepadTouchpadControlMode { Absolute = 0, Relative = 1, Direction = 2 }
GamepadGyroControlMode     { Absolute = 0, Relative = 1, Direction = 2 }
DeviceGyroControlMode      { Absolute = 0, Relative = 1, Direction = 2 }
```

The shared `ControlMode` stays a runtime-contract type only. The values line up at `0/1/2` so
`GeneralMode` is a trivial map, while `[RuleEnumValid]` validates each device against its own enum,
a mode can be dropped from one device without touching the rest, and a device-unique mode is added
in one place. `Mode` therefore lives on each concrete group, not on the base.

`ControlsSettings.ClassicControlsType` is **removed** (no gameplay consumer, role fully superseded)
and the `UserSettings` generation bumped. No migration is written: the settings file is
local device state, not player content. `UserSettings.Reset()`/`Copy()`/`Pull()` must cover every
new group or `SettingsView`'s Reset button silently leaves them untouched.

Every group follows the SDK's existing shape - parameterless constructor with the defaults, full
constructor, `Reset()`, `Copy()`, `Pull(source)`, hand-written `Equals`/`GetHashCode`.
`BaseDeviceControlsSettings` mirrors `BaseGraphicsSettings` in `Models/SettingGroups/Graphics/`.

## 6. Static rules and the three gates

`Assets/Code/Core/Models/Controls/InputPlatformRules.cs` - pure functions, testable with no device
attached, following the `LevelPlayerSettings.GetRenderScale(bool isMobile)` precedent of taking the
platform decision as an argument rather than reading `Application` inside:

```csharp
enum PlatformKind : byte { Desktop, Mobile, Console, XR }   // extensible

static ControlDevice   GetPermitted(PlatformKind kind);
static ControlDevice[] GetDefaultPriority(PlatformKind kind);
static ControlMode     GetDefaultMode(PlatformKind kind, ControlDevice device);
static PlatformKind    Resolve(bool isMobile);
```

Two gates, and conflating them is the mistake to avoid:

| Gate | When | Example of a "no" |
|---|---|---|
| `Permitted` | static, per platform | `DeviceGyro` on Desktop |
| `Present` | runtime | pad unplugged; `SystemInfo.supportsGyroscope == false` |

Defaults:

- **Desktop**: `KeyboardMouse(Absolute)` -> `Gamepad(Direction)` -> `Touchscreen(Relative)` for
  Surface-class tablets. `DeviceGyro` is not permitted.
- **Mobile**: `Touchscreen(Relative)` -> `DeviceGyro(Direction)` -> `Gamepad(Direction)` ->
  `KeyboardMouse(Direction)` for Android with a mouse attached.

There is no capability-by-scene table any more (see §0): every permitted, present, active device may steer
the avatar, wherever that avatar lives.

## 7. Resolving the active device

`Assets/Code/Services/Shared/Controls/ControlDeviceResolver.cs`:

```
Manual -> ManualDevice, if Permitted && Present && Active
          otherwise fall through below and record it in UserLogger
Auto   -> candidates = Active && Permitted && Present
          empty     -> first Permitted && Present by DefaultPriority, recorded in UserLogger
          otherwise -> most recently used among candidates, effective the frame it reports input
          at start  -> first candidate by Priority
```

Priority decides startup and ties; most-recently-used decides hot switching. That is what keeps the
priority list from being decorative. Last-used detection is `InputAction.activeControl.device` inside
`InputSystem.onActionChange` (confirmed present in 1.19.0), plus a driver-owned flag for gyro and
touchpad, which have no `InputAction` behind them.

**The "at least one active" invariant is checked in three places**: an SDK rule on
`ControlsSettings`, the UI (the last remaining checkbox cannot be cleared), and settings load (a
corrupt file falls back to platform defaults and logs it). Without all three a player can lock
themselves out of controlling the game.

## 8. Changes to existing code

### `AvatarController` (`Assets/Code/Services/Shared/Avatars/AvatarController.cs`)

`UpdateAvatar(float2 direction)` becomes `UpdateAvatar(in AvatarInput input)`:

```csharp
public readonly struct AvatarInput
{
    public readonly bool   HasTarget;   // cursor mode
    public readonly float2 Target;      // cursor position in world space
    public readonly float2 Direction;   // Direction mode
}
```

- With `HasTarget`: `toTarget = Target - RunData.avatarPosition`, `dist = length(toTarget)`,
  `direction = dist > eps ? toTarget / dist : float2.zero`, `nextMove = dist > eps`.
- The integration line (currently line 141) becomes `step = targetSpeed * dt`, then
  `if (HasTarget && !inDash) step = min(step, dist)`.
- **The clamp is deliberately skipped during a dash.** Clamping it would make a dash with the cursor
  nearby do nothing at all, and would destroy the fixed dash distance the whole
  `dashSpeed`/`dashTime` balance is built on.
- `GetTargetMove`, squish, eyes, effects, `_prevMove`/`_stopTime` need no change - they read only
  `direction`/`nextMove`, which cursor mode computes as above.
- `AvatarController.Settings` is untouched: `moveSpeed`/`dashSpeed`/`dashTime`/`dashCooldown` are
  game balance, not player settings.

### `KeybindingsService` (`Assets/Code/Services/Shared/KeybindingsService.cs`)

Stays what it already is - UI actions (`Cancel`, `Delete`, `Digit1..7`, and `Space` as the editor's
play/pause). `VirtualMoveDirection`, `VirtualSpace`, `PressVirtualSpace` and `MoveDirection` are
**removed**; their whole role moves into `IControlDriver`. The five `// TODO temporary` sites go
away together, which is exactly what the TODO block itself asks for.

### `BaseAvatarService` (`Assets/Code/Services/Root/Utils/BaseAvatarService.cs`)

`GetDirection()` becomes `GetInput(avatarPosition)` returning an `AvatarInput` via
`ControlService`. The `SubscribeSpace`/`SubscribeShift` dash subscriptions are replaced by
`ControlSample.DashPressed`, since each device carries its own dash source. `SubscribeInteract`
(blink) stays. `ClampToCameraView` is reused unchanged.

### `EditorAvatarService` (`Assets/Code/Services/GameEditor/Services/EditorAvatarService.cs`)

Nothing extra to pass - the same settings drive the preview avatar, and the editor's own tooling runs on
the editor's own input. The existing `UIFocusUtils.IsEditingText` guard stays, and cursor drivers
additionally respect `EditorInputCameraView.ClaimPointer` so a gizmo drag is never also an avatar move.

### `CameraMath` (`Assets/Code/Core/Utils/CameraMath.cs`) - a real letterbox bug

`ScreenToLocal2D` derives its extents from `camera.GetCameraHalfSize()` and **ignores
`camera.rect`**, while `GameCameraService.Tick()` sets
`_camera.rect = CameraMath.CalculateCameraTargetRect(cameraTransform.Aspect)` and forces
`camera.aspect`. The editor camera is full-screen, which is why this has never shown up. For a
gameplay cursor it is a constant offset the size of the letterbox bars. Add a viewport-aware
overload and route the cursor drivers through it. `ScreenToWorld2D` is currently dead code -
`EditorInputCameraView` hand-inlines it as `_cameraStart + entry.LocalPosition` - and the cursor
path revives it.

### `Services.Game` - on-screen controls

`TouchControlsView` and `TouchJoystickView` are deleted along with the `touch-controls` block in
`Assets/UI Toolkit/UXML/Game/GameScreen.uxml`. They are replaced by `OnScreenControlsView`, which
reads anchors, sizes, icon and `Handedness` from settings and shows only what the active device and
mode require: `Touchscreen.Direction` gets joystick plus dash button, `DeviceGyro` with
`DashSource == ScreenButton` gets the button alone. The `MaxTravelPixels = 100f` and
`DeadZone = 0.18f` constants move into settings, as their own TODO already requests.

### The inframe cursor

`Assets/Code/Services/Root/Services/InframeCursorService.cs`, alongside `InframeAvatarService` and
built the same way: `LevelStateBuilder.AddInframeShape(ShapeId.Circle)`, ids from
`InframeObjectIdPool`, position written into `LevelState.Instances.Positions` once per frame.
**The state struct is a value type - the getter returns a copy and the write-back is mandatory**;
`Docs/Architecture/INFRAME_SERVICES.md` ("`InframeAvatarService`") records what dropping that write did to the avatar's effects last time.
The layer comes from the reserved `ValueRules.MinLayerGizmos` band so the cursor always draws over
level content.

### `EnhancedTouch`

`EnhancedTouchSupport.Enable()` is called nowhere in the project today. Multi-finger tracking (second
finger as dash) requires it. Enable it in `RootEntryPoint` next to the settings load and disable it
in `Dispose`.

## 9. New files

```
Assets/Plugins/BH.SDK/  (submodule, Rule 4)
  Models/SettingGroups/Controls/{ControlsSettings, CommonControlsSettings,
      BaseDeviceControlsSettings, GamepadSharedControlsSettings,
      KeyboardMouseControlsSettings, TouchscreenControlsSettings, GamepadControlsSettings,
      GamepadTouchpadControlsSettings, GamepadGyroControlsSettings, DeviceGyroControlsSettings}.cs
  Models/Enum/Settings/{ControlDevice, ControlMode, DeviceSelection,
      GamepadBrand, GamepadGlyphStyle, GamepadButtonMask, MouseButton,
      KeyboardMouseControlMode, TouchscreenControlMode, GamepadControlMode,
      GamepadTouchpadControlMode, GamepadGyroControlMode, DeviceGyroControlMode}.cs

Assets/Code/Core/
  Models/Controls/InputPlatformRules.cs
  Utils/CursorResolver.cs                    pure cursor math
  Utils/CameraMath.cs                        viewport-aware overloads (edit)

Assets/Code/Services/Shared/Controls/
  ControlSample.cs, IControlDriver.cs, ControlDeviceResolver.cs, ControlService.cs
  Drivers/{KeyboardMouseDriver, TouchscreenDriver, GamepadDriver,
           GamepadTouchpadDriver, GamepadGyroDriver, DeviceGyroDriver}.cs
  GamepadBrandDetector.cs

Assets/Code/Services/Root/Services/InframeCursorService.cs
Assets/Code/Services/Root/Views/ControlsSettingsView.cs
Assets/Code/Services/Game/Views/OnScreenControlsView.cs

Assets/UI Toolkit/UXML/Root/ControlsScreen.uxml   + ControlsStyle.uss (Rule 6 allows a new sibling)
```

No new `.asmdef` is required; everything fits existing assemblies.

Registration: `ControlService`, the six drivers and `ControlDeviceResolver` are `RootScope`
singletons like `InframeAvatarService`, **not** per-scope - last-used device and gyro calibration
have to survive a screen swap. `InframeCursorService` likewise. `ControlsSettingsView` registers
per-scope via `builder.RegisterView<T>(root, "controls-screen")` in `GameScope`/`MenuScope`/
`EditorScope`, exactly as `SettingsView` does.

## 10. UI

The Controls tab in `SettingsScreen.uxml` currently holds a single dropdown. It is replaced by the
whole control tree, inline in that same tab - not a separate screen (see §0.5).

**`SettingsValues` must not be extended for this.** It is flat one-field-per-line by design -
`Docs/Architecture/SHARED_UI.md` ("Settings plumbing") says outright to resist collapsing it into a reflection-driven loop -
whereas this screen needs a reorderable list and fields whose visibility depends on `Mode`. Hence a
separate `ControlsSettingsView`.

```
[Common]      Selection, ManualDevice, Cursor*
[Priority]    reorderable list of six rows, drag or up/down buttons:
                [x] Keyboard & Mouse    [Absolute v]
                [x] Touchscreen         [Relative v]
                [ ] Gamepad             [Direction v]
                [-] Device Gyroscope    (not permitted here -> row disabled)
[Device]      expands for the selected row:
                Mode, base fields + device-unique fields + fields gated on Mode
(the pad's dash buttons are part of the Gamepad device panel itself)
```

Element names are `kebab-case` (`controls-screen`, `controls-priority-list`,
`controls-device-panel`). Localization uses the same `LocalizedString` bindings as
`SettingsScreen.uxml` (table GUID `e8e08775e57045841a1ff26de2b75100`). Persistence goes through the
same `FileLoaderService.DebounceSave` plus `GameData.SettingsChanged()` path `SettingsView` uses.

## 11. Tests

Every test carries the three attributes and every `Tests/` folder owns its `Metadata.cs` (Rule 8).

| Where | What | Category |
|---|---|---|
| `Core/Tests/InputPlatformRulesTests.cs` | permitted / capability / priority / default modes per platform; `Priority` is a permutation with no gaps or duplicates | `VeryEasy`, `Easy` |
| `Core/Tests/CursorResolverTests.cs` | absolute remap, relative accumulation, clamp into the camera rect, letterbox correction | `Easy` |
| `Core/Tests/CameraMathTests.cs` | viewport-aware overloads agree with the old ones on a full-screen camera | `Easy` |
| `Services.Shared/Tests/ControlDeviceResolverTests.cs` | Auto and Manual, empty candidate set, the at-least-one-active invariant, corrupt-file fallback | `Normal` |
| `Services.Shared/Tests/AvatarControllerTests.cs` | chase without overshoot, dash ignoring the clamp, dash on a zero vector using `avatarAngle`, cooldown | `Normal` |
| `BH.SDK/Tests/` | round trip of every new group, `Reset`/`Copy`/`Pull`/`Equals`, `[RuleEnumValid]` on each mode enum | `Hard` |

`Assets/Code/Services/Shared/Tests/` does not exist and has **no `.asmdef`**. Per Rule 5 create the
folder and the tests anyway, and ask the author to add `Services.Shared.Tests.asmdef` separately -
do not block the work on it.

## 12. Verified package facts and open assumptions

Verified by reading `Library/PackageCache/com.unity.inputsystem@21a28c3a6c83` (version 1.19.0):

1. **Gamepad touchpad position does not exist in this package.** `Plugins/DualShock/
   DualShockGamepad.cs` exposes `touchpadButton` (a `ButtonControl`) and nothing else; the file opens
   with `////TODO: speaker, touchpad`. `TouchControl` is referenced in 18 files, none of them under
   `Plugins/DualShock/`. This is why `PositionSource` is an enum carrying `RawHid` (a custom
   `InputControlLayout` over the raw report - the byte map is present but commented out at
   `DualShockGamepadHID.cs:1011`) and `FallbackStick`. `Auto` picks the best available. The device
   stays in the list regardless, simply reporting `Present == false` until a source exists.
   Xbox pads have no touchpad at all, so there `Present` is permanently false.
2. **Gamepad gyro is likewise not exposed** by this package; same source mechanism, same `Present`
   handling.
3. **`DualShockGamepadHID` is guarded** to `UNITY_EDITOR || UNITY_STANDALONE_* || UNITY_WSA`. Console
   backends ship in platform packages not present in this project, so `Present` there resolves at
   runtime on the actual hardware.
4. **Available and confirmed**: `InputUser.onChange`, `InputUser.onUnpairedDeviceUsed`,
   `InputSystem.onActionChange`, `InputAction.activeControl`, `InputDevice.lastUpdateTime`,
   `Touchscreen.touches` (`MaxTouches = 10`), `EnhancedTouch.Touch.activeTouches` /
   `onFingerDown`/`onFingerUp`/`onFingerMove`.
5. **Frame ordering, pre-existing.** `LevelPlayer.Simulate` tests collisions against the player
   position written in the *previous* frame - `PlayerService.Tick` calls `Simulate` before firing
   `LevelSimulated`, and only that event drives `OnLevelSimulated` -> `UpdateOverlap`. This rewrite
   neither fixes nor worsens it, but cursor control will make the lag more visible. Worth checking by
   hand and filing separately.

## 13. Manual verification checklist

Automated tests run through `unity-mcp` (Rule 7):

```
run_tests(mode: "EditMode", category_names: [
  "BH.Shared", "BH.Core", "BH.GamePlayer", "BH.GameEditor", "BH.Services.GameEditor", "BH.SDK"
])
```

with `BH.Services.Shared` added once its asmdef exists. Everything below is what the suite cannot
answer:

1. **PC, mouse.** Menu to level. Hold LMB - the avatar drives to the cursor and stops on it without
   jitter. Release - it stops (`AbsoluteRequireHold`). Dash on Space and on double click. Clear
   `AbsoluteRequireHold` - it follows without holding.
2. **PC, relative.** Set `KeyboardMouse.Mode = Relative`. An inframe cursor appears on the avatar,
   moves by mouse delta, the OS cursor is hidden. The cursor stops at the camera bounds instead of
   leaving them.
3. **PC, direction.** WASD behaves as before, no cursor, dash from the current angle.
4. **Letterbox.** Resize the window to 21:9 and to 4:3 - in Absolute mode the in-world cursor
   coincides with the OS cursor in both. This is the check for the `CameraMath` fix.
5. **Phone or Device Simulator.** Default is `Touchscreen.Relative`: drag anywhere and the avatar
   follows the virtual cursor; a second finger anywhere dashes. Switch to `Absolute` - the avatar
   sits under the finger offset by `FingerOffset`. Switch to `Direction` - joystick and dash button
   appear, and `Handedness` mirrors them.
6. **Gamepad.** Plug one in mid-level without opening a menu - `Auto` switches on the first press.
   Check both brands if available: glyphs and `DashButtons`. Unplug it - control returns to the
   keyboard rather than freezing.
7. **Priority and activity.** Clear every device but one - the last checkbox refuses to clear. Hand
   edit `PersistentData/settings` so every `Active` is false - the game starts on platform defaults
   and says so in `UserLogger`.
8. **Editor.** Open the in-game editor. LMB pans, selects and drags gizmos; RMB drives the preview
   avatar and nothing else. Hold RMB to steer and press LMB while holding it - panning still starts,
   with no warning in the console. Cursor modes do not interfere with gizmos or the viewport, and
   gameplay-only methods (gyro, touchpad) never activate there at all. Leave the editor and check the
   game screen still steers on the authored button (LMB by default).
9. **Menu.** Mouse and touch always work. Gyro and touchpad have no effect on navigation.

## 14. The 2026-09-28 rework: fewer settings, a gyro with no locality

Driven by player feedback after 1.0.0, planned in `Docs/Plans/CONTROLS_REWORK_PLAN.md`, and landed
in user-settings generation 2 together with that generation's other changes (one bump, not two).
Three decisions reverse parts of the design above; each is scoped to what it replaced.

- **The priority list and the manual pin are gone** (§5 `Priority`, `Common.Selection`,
  `Common.ManualDevice`; §7's manual branch). Players found the priority system the hardest part of
  the Controls tab, and it only ever decided the first frame and ties - recency (§7) already decided
  everything a player could see. The leader is the device used last; the first frame and a tie use
  `InputPlatformRules.GetDefaultPriority`, which is no longer a setting. The Controls tab lost its
  list entirely: every device is its own foldout, all open, each with its Active checkbox first.
- **Dash and pause come from every eligible device; steering still from one.** A dash never counts as
  use (`ControlSample.HasInput`), because a pad button pressed while the mouse steers would otherwise
  hand the lead to a stick resting at zero. A gamepad's buttons stopped being a setting: every button
  but Start and Select dashes, Start toggles the pause, and the game screen ignores a pad's Cancel
  (East) - Back again inside the pause window. The manual blink on `Interact` (pad North, keyboard `E`)
  was deleted with its action; nobody had asked for it.
- **The gyro lost every form of locality** (§5 `CalibrateOnStart`, `TiltCenter`, `AxisMapping`,
  `MaxTiltAngle`, and the angular-velocity `Relative` mode). Rest is the phone lying flat, screen up,
  against gravity (`GyroTiltMath`); the tilt's reach is the shared `Sensitivity` (1 = full deflection
  at 20°). Calibration made "centre" mean however the phone was held at some earlier moment - a level
  start, a screen rotation - and players read the drift as a broken sensor. `Relative` went because
  a rate has no absolute up and drifts by integration. The migrator carries a tuned `MaxTiltAngle`
  over as the sensitivity reaching full deflection at the same angle, and maps `Relative` to
  `Direction`. Screen rotation stays the Input System's job (§12 still holds); the driver warns once
  if `compensateForScreenOrientation` is ever off. **Not verified on a device yet** - the sign
  convention (right edge down = +X, top edge down = +Y) is the marble convention, and `InvertX/Y`
  remain for anyone it reads backwards to.

## 15. Control-core facts the code points at

Present-tense facts about the control core that are not obvious from the drivers; none is a setting.

**Resolver and service**
- `ControlService` samples lazily and caches per frame instead of running on a Tick: the avatar
  services run off `PlayerService.LevelSimulated`, and a Tick-driven sample would land before or after
  it depending on VContainer's registration order - one frame of lag, visible as cursor lag on one
  screen only.
- The resolver falls back to the first permitted and present device when NOTHING is a candidate: a
  player who cannot move cannot open the menu that would fix it.
- Usage is reported from `GetInput` (`ReportUsage`), not from sampling: the settings readout samples
  every frame and the menu's pointer is not control input, so "last device used" answers about the game.
- The platform kind is read through `UnityEngine.Device.Application` (the Device Simulator shims only
  those wrappers); it is resolved once, in the constructor, so every per-platform answer follows the
  simulated device.
- The screen root is set by `RootChildService` (the one place every document passes through) and
  cleared by its owner at teardown; a stale root would gate the next screen against a dead tree.
- A claimed key (`ClaimKeys`) is how the editor's Space stays play/pause without a Space dash; the
  alternative, dropping Space from the shipped dash keys, takes it from every player for one screen.
  The hold-button override MOVES steering rather than removing the button, because the hold button is
  the ONLY way Absolute mode steers, and it is never written to settings.
- The on-screen stick's origin is not part of a `ControlSample` (Direction mode has no cursor), so the
  view reaches it by casting the driver (`TryGetTouchStickOrigin`).

- **The gyro is off by default EVERYWHERE, the phone that has one included** (`InputPlatformRules
  .GetDefaultActive`), and it is the one device whose default had to be reversed rather than tuned. Three
  properties compound into a device that takes over unasked: it reports a DIRECTION every frame, so any tilt
  past its dead zone is real input and `ControlDeviceResolver` hands it the lead on recency (a phone held in
  two hands is never still, so it wins against a thumb that is only sometimes down); its rest is the phone
  lying flat, so a phone held at a comfortable angle reads as a constant deflection; and its default dash is
  `GyroDashSource.AnyScreenTap`, so while it leads every tap anywhere is a dash, the editor's own viewport
  included - where it is worst, since the preview avatar shares the stack and an author holding a phone tilts
  it constantly. Tilt steering stays a real scheme and every number is settable; it is just never opted OUT of.

**Cursor**
- `_hasCursor` (is one DRAWN) and `_cursorKnown` (where it was left) are separate. A phone ships the
  gyro beside the touchscreen and a gyro is a Direction device, so any tilt while a thumb drags takes
  the lead for a frame, drops the cursor and made the next press BIRTH a cursor; under
  `Common.CursorRecenter` that birth is on the avatar and the drag restarted from under the player.
  `_cursorKnown` is cleared only by a session reset (level start, respawn, settings change).
- "A cursor exists" is a per-frame answer from "an avatar asked for input RECENTLY", never a stored
  flag (a flag outlives a toggled-off preview avatar or an ended level and draws a lone cursor).
  Recently, not this frame: `InframeCursorService` draws from Tick and avatars steer from
  `LevelSimulated`, which VContainer does not order.
- A pointer resolves against `ViewRect`, a stick or tilt against `ClampRect` (a normalized deflection
  has no place on screen; resolving it against a panned-away editor view parks the cursor mid-view).
  `ViewRect` is the real Unity camera (the level camera copied onto it in the game, a freely panned
  view in the editor); `ClampRect` is the level camera, because the avatar is bounded by it. The
  previous view rect is carried into the current frame so a relative cursor keeps its screen anchoring
  under a moving camera; it is recorded on every frame including idle and damaged ones, so the carry
  spans one frame of camera motion at most.
- The idle path re-clamps `_cursorTarget` instead of replaying it (the camera moves, the avatar radius
  is animated, and a stale target makes the avatar and its own clamp fight). The clamp uses the
  avatar's radius because the avatar stops one radius short of the camera edge; it is the camera
  clamp, not collision.
- While the damage gate suppresses the cursor, the target is PINNED to the avatar, so both ways out of
  the window (stage 3, or the player grabbing the cursor mid-knockback) land under the avatar with no
  case of their own. The dash is still forwarded then: nothing comes of it (knockback outranks a dash
  in `AvatarController.GetTargetMove`), but the cursor's state must not decide whether a press is read.
- `CursorDamageGate` takes only pointer devices: a stick or tilt has no "let go", and hiding the
  cursor would lie about where the avatar is steered. It is split out of the service because it is
  decidable from four bools while the service needs a camera, a panel and a loaded level.
- `CursorReturn` off keeps the cursor where it was left and only a hit moves it (a finger lifts to
  reposition far more often than to stop); on snaps it back onto the avatar as after a hit. Generation 1
  had one shared switch, off for everyone, which playtests read as a bug on a mouse.
- `ControlSample.HasInput` excludes an Absolute payload (a position is a state: a resting mouse or a
  stick a hair outside its dead zone reports non-zero forever, and two such devices traded the lead
  per frame); absolute intent is MOVEMENT of the position, seen only by `EnsureSampled` against the
  previous frame, with `AbsoluteMoveThreshold` as noise rejection rather than a dead zone. An idle
  sample is not a measured zero (an Absolute zero is the camera centre), hence `HasPayload`.

**Coordinates and UI**
- `ControlInputMath` reads the letterbox from `LetterboxState`, not `camera.rect`: the camera is
  full-screen at constant pixel size because a moving viewport made URP reallocate render targets
  (`CAMERA_LETTERBOX_HISTORY.md`).
- `ControlPointerGuard` allow-list: the surface is marked with a UXML class; a screen that marks
  nothing falls back to its document root. A deny-list has to name what counts as interactive and is
  wrong somewhere (a Button's focusable flag is a UI Toolkit detail, timelines take drags unfocusable).
  The panel size comes from the root layout, not PanelSettings' reference resolution, so every scale
  mode lands on the number the elements were laid out with.
- `OnScreenControlsView` replaced `TouchControlsView`/`TouchJoystickView`, which OWNED input; this
  one draws what `OnScreenLayout` and the touch driver report, so the two are one computation used
  twice. Elements stay `picking-mode="Ignore"` (a pointer-accepting element swallows the touch it
  draws). It shows only when the leader needs it (stick under Touchscreen.Direction, a dash button
  under a gyro binding one); elsewhere a permanent overlay would cover play area for nothing. The
  base is drawn at the driver's measured origin ("Joystick Follows Finger"), not at the anchor.
- `OnScreenLayout` sizes by the SHORT axis (on 1080x1920 a height fraction is 1.78x larger than on
  1920x1080, 2.33x on 9:21; above 1:1 the factor is 1, pinned by `OnScreenLayoutTests`). `CenterOn`
  is NOT clamped to the screen: a clamp would move what is drawn away from what the driver measures.
- `TouchStickMath` keeps travel in PIXELS (a thumb moves the same distance on any aspect) while the
  positions around it are screen fractions.

**Drivers**
- A touch tap is a RELEASE, never a press: a press made every finger landing a candidate, so the
  second stroke of "drag, lift, drag" dashed at the START of a gesture meant as movement. A release
  also knows whether the finger moved.
- The stick origin is the finger's own down point (`startScreenPosition`), recomputed per frame;
  taking the first sampled position bakes the thumb's travel since touch-down into the deflection for
  the whole gesture. The stick finger is remembered by id, or a dash tap on the same half would take
  the stick over mid-gesture and deflect it by the distance between two thumbs.
- Gyro: gravity (`GravitySensor`, else `Accelerometer`), because a rate has no absolute up and
  drifts; its one blind spot, yaw, no tilt control needs. Sensors are disabled by default, so
  `IsPresent` is not "exists" (an unenabled sensor reads zeroes, i.e. a phone lying flat). The gamepad
  gyro was modelled and removed: no layout the Input System ships exposes it. Smoothing runs BEFORE
  the dead zone (a tremor is a real signal; a dead zone first only cuts the part near centre) and only
  this driver reads `Smoothing`.
- Gamepad reads the stick UNPROCESSED so the player's `DeadZone` is the only one (the layout's
  `stickDeadzone` stacks with it and rescales). Direction is what a pad player expects, Absolute a
  small absolute pad, Relative a trackball. Start pauses, Select is free, anything else dashes.
- Keyboard+mouse: both cursor modes hold a button by default (a permanent follow chases the cursor
  across the HUD). Relative is a difference of two POSITIONS, not `Mouse.delta` (the OS applies
  acceleration, speed and DPI to the pointer; delta drifts from the visible arrow at exactly that
  rate), which is only safe because the OS cursor is neither captured nor hidden (a captured pointer
  cannot reach the pause button; a locked one reports no position change). Accepted cost: the
  in-world cursor stops when the OS pointer hits the screen edge. The hold is asked of the UI once on
  the press (`IsSteering`; touch twin `MoveBeganOverUi`); without a hold there is no press, so it
  stays per frame. The double click uses the same (possibly overridden) hold button.

**Interface device**
- `InterfaceDeviceTracker` answers a different question from the resolver (who drives the INTERFACE,
  not the avatar; a pad switched off for gameplay still moves a menu). Its first answer is never
  announced (usually the mouse anyway, so picking a pad up afterwards is a change); it is pure so the
  half worth pinning is testable.
