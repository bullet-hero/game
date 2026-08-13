# CONTROLS_HISTORY

Design record for the rewrite of the gameplay control core, written 2026-08-14 so the work can be
picked up in a fresh session without redoing the exploration or re-asking the author. Nothing here
has been implemented yet — this is the agreed design, not a changelog.

## 1. Why

All avatar control today is a single direction vector:

```
KeybindingsService.MoveDirection (normalized Vector2)
  -> BaseAvatarService.GetDirection()
  -> AvatarController.UpdateAvatar(float2 direction)
  -> RunData.avatarPosition += dir * speed * dt
```

There is no cursor-driven control of any kind. Touch is a placeholder — `KeybindingsService`'s
`VirtualMoveDirection`/`VirtualSpace` layer plus `TouchControlsView`/`TouchJoystickView` — marked
`// TODO temporary` in five places, and unconditionally visible on every platform.
`ControlsSettings.ClassicControlsType {Keyboard, Mouse}` is persisted and bound in the settings UI
but **has no consumer in gameplay at all**. There are no per-platform control defaults; the only
platform split anywhere in the runtime is `LevelPlayerSettings.Profile`.

The goal is a control core where **six input sources x three modes** is a uniform matrix, every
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
- **The cursor is a real inframe object in world space**, like the avatar — not a UI overlay.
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
both clamp through the existing `CollisionUtils.ClampCircleInRect`, the same call the avatar
already uses. `Direction` produces no cursor.

## 4. Device x mode matrix

| Device | Absolute | Relative | Direction |
|---|---|---|---|
| `KeyboardMouse` | **mouse position** (PC default) | lock + delta x sens | WASD |
| `Touchscreen` | finger is the cursor | **drag delta** (mobile default) | on-screen joystick |
| `Gamepad` | stick deflection is the position | stick moves the cursor | **stick is direction** (default) |
| `GamepadTouchpad` | **finger on the pad is the position** | finger delta | drag from touch origin |
| `GamepadGyro` | tilt angle is the position | **angular velocity is delta** | tilt is direction |
| `DeviceGyro` | tilt angle is the position | angular velocity is delta | **tilt is direction** (default) |

The matrix is deliberately uniform. Every one of the six genuinely supports all three, which is what
lets one driver interface cover them instead of eighteen special cases.

## 5. Settings tree

Lives in `Assets/Plugins/BulletHeroSDK` (its own submodule, Rule 4 — edit it there).

```
UserSettings.Controls : ControlsSettings
|
+-- Common : CommonControlsSettings
|   +-- Selection      : DeviceSelection {Auto, Manual}   default Auto
|   +-- ManualDevice   : ControlDevice                     Manual only
|   +-- SwitchCooldown : float                             debounce for auto switching
|   +-- CursorVisible  : bool
|   +-- CursorScale    : float
|   +-- CursorRecenter : bool                              cursor is born on the avatar
|
+-- Priority : ControlDevice[6]   a permutation, each exactly once; priority and UI order
|
+-- GamepadShared : GamepadSharedControlsSettings          shared by all three gamepad sources
|   +-- Brand       : GamepadBrand {Auto, PlayStation, Xbox, Nintendo, Generic}
|   +-- GlyphStyle  : GamepadGlyphStyle {FollowBrand, PlayStation, Xbox, Nintendo, Abstract}
|   +-- DashButtons : GamepadButtonMask
|
+-- six device groups, all : BaseDeviceControlsSettings
    |   +-- Active      : bool        invariant: at least one active among Permitted
    |   +-- Contexts    : ControlContext mask {Game, Editor, Menu}   may only narrow Capability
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
    +-- GamepadTouchpad : GamepadTouchpadControlsSettings
    |   +-- Mode                : GamepadTouchpadControlMode   default Absolute
    |   +-- PositionSource      : {Auto, NativeTouchpad, RawHid, FallbackStick}
    |   +-- PadArea             : Rect
    |   +-- DashOnTouchpadClick : bool
    |
    +-- GamepadGyro : GamepadGyroControlsSettings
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
and `DataVersion(DataDomains.UserSettings)` bumped. No migration is written: the settings file is
local device state, not player content. `UserSettings.Reset()`/`Copy()`/`Pull()` must cover every
new group or `SettingsView`'s Reset button silently leaves them untouched.

Every group follows the SDK's existing shape — parameterless constructor with the defaults, full
constructor, `Reset()`, `Copy()`, `Pull(source)`, hand-written `Equals`/`GetHashCode`.
`BaseDeviceControlsSettings` mirrors `BaseGraphicsSettings` in `Models/SettingGroups/Graphics/`.

## 6. Static rules and the three gates

`Assets/Code/Core/Models/Controls/InputPlatformRules.cs` — pure functions, testable with no device
attached, following the `LevelPlayerSettings.GetRenderScale(bool isMobile)` precedent of taking the
platform decision as an argument rather than reading `Application` inside:

```csharp
enum PlatformKind : byte { Desktop, Mobile, Console, XR }   // extensible

static ControlDevice   GetPermitted(PlatformKind kind);
static ControlContext  GetCapability(ControlDevice device);
static ControlDevice[] GetDefaultPriority(PlatformKind kind);
static ControlMode     GetDefaultMode(PlatformKind kind, ControlDevice device);
static PlatformKind    Resolve(bool isMobile);
```

Three gates, and conflating any two of them is the mistake to avoid:

| Gate | When | Example of a "no" |
|---|---|---|
| `Permitted` | static, per platform | `DeviceGyro` on Desktop |
| `Capability` | static, per device x context | `DeviceGyro` in Menu or Editor |
| `Present` | runtime | pad unplugged; `SystemInfo.supportsGyroscope == false`; touchpad position unavailable; an Xbox pad has neither gyro nor touchpad |

Defaults:

- **Desktop**: `KeyboardMouse(Absolute)` -> `Gamepad(Direction)` -> `GamepadTouchpad(Absolute)` ->
  `GamepadGyro(Relative)` -> `Touchscreen(Relative)` for Surface-class tablets. `DeviceGyro` is not
  permitted.
- **Mobile**: `Touchscreen(Relative)` -> `DeviceGyro(Direction)` -> `Gamepad(Direction)` ->
  `GamepadGyro(Relative)` -> `GamepadTouchpad(Absolute)` -> `KeyboardMouse(Direction)` for Android
  with a mouse attached.

Capability by context: `KeyboardMouse`/`Touchscreen` are `Game|Editor|Menu`; `Gamepad` is
`Game|Editor`, gaining `Menu` when gamepad UI navigation ships; `GamepadTouchpad`/`GamepadGyro`/
`DeviceGyro` are `Game` only.

## 7. Resolving the active device

`Assets/Code/Services/Shared/Controls/ControlDeviceResolver.cs`:

```
Manual -> ManualDevice, if Permitted && Present && Active && Contexts.Has(ctx)
          otherwise fall through below and record it in UserLogger
Auto   -> candidates = Active && Permitted && Present && Contexts.Has(ctx)
          empty     -> first Permitted && Present by DefaultPriority, recorded in UserLogger
          otherwise -> most recently used among candidates, subject to SwitchCooldown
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
- `GetTargetMove`, squish, eyes, effects, `_prevMove`/`_stopTime` need no change — they read only
  `direction`/`nextMove`, which cursor mode computes as above.
- `AvatarController.Settings` is untouched: `moveSpeed`/`dashSpeed`/`dashTime`/`dashCooldown` are
  game balance, not player settings.

### `KeybindingsService` (`Assets/Code/Services/Shared/KeybindingsService.cs`)

Stays what it already is — UI actions (`Cancel`, `Delete`, `Digit1..7`, and `Space` as the editor's
play/pause). `VirtualMoveDirection`, `VirtualSpace`, `PressVirtualSpace` and `MoveDirection` are
**removed**; their whole role moves into `IControlDriver`. The five `// TODO temporary` sites go
away together, which is exactly what the TODO block itself asks for.

### `BaseAvatarService` (`Assets/Code/Services/Root/Utils/BaseAvatarService.cs`)

`GetDirection()` becomes `GetInput(ControlContext ctx)` returning an `AvatarInput` via
`ControlService`. The `SubscribeSpace`/`SubscribeShift` dash subscriptions are replaced by
`ControlSample.DashPressed`, since each device carries its own dash source. `SubscribeInteract`
(blink) stays. `ClampToCameraView` is reused unchanged.

### `EditorAvatarService` (`Assets/Code/Services/GameEditor/Services/EditorAvatarService.cs`)

Passes `ControlContext.Editor`. No dedicated setting is needed — gameplay-only methods simply lack
`Editor` in their capability and the resolver drops them. The existing `UIFocusUtils.IsEditingText`
guard stays, and cursor drivers additionally respect `EditorInputCameraView.ClaimPointer` so a gizmo
drag is never also an avatar move.

### `CameraMath` (`Assets/Code/Core/Utils/CameraMath.cs`) - a real letterbox bug

`ScreenToLocal2D` derives its extents from `camera.GetCameraHalfSize()` and **ignores
`camera.rect`**, while `GameCameraService.Tick()` sets
`_camera.rect = CameraMath.CalculateCameraTargetRect(cameraTransform.Aspect)` and forces
`camera.aspect`. The editor camera is full-screen, which is why this has never shown up. For a
gameplay cursor it is a constant offset the size of the letterbox bars. Add a viewport-aware
overload and route the cursor drivers through it. `ScreenToWorld2D` is currently dead code —
`EditorInputCameraView` hand-inlines it as `_cameraStart + entry.LocalPosition` — and the cursor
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
**The state struct is a value type — the getter returns a copy and the write-back is mandatory**;
`Services/Root/CLAUDE.md` records what dropping that write did to the avatar's effects last time.
The layer comes from the reserved `ValueRules.MinLayerGizmos` band so the cursor always draws over
level content.

### `EnhancedTouch`

`EnhancedTouchSupport.Enable()` is called nowhere in the project today. Multi-finger tracking (second
finger as dash) requires it. Enable it in `RootEntryPoint` next to the settings load and disable it
in `Dispose`.

## 9. New files

```
Assets/Plugins/BulletHeroSDK/  (submodule, Rule 4)
  Models/SettingGroups/Controls/{ControlsSettings, CommonControlsSettings,
      BaseDeviceControlsSettings, GamepadSharedControlsSettings,
      KeyboardMouseControlsSettings, TouchscreenControlsSettings, GamepadControlsSettings,
      GamepadTouchpadControlsSettings, GamepadGyroControlsSettings, DeviceGyroControlsSettings}.cs
  Models/Enum/Settings/{ControlDevice, ControlMode, ControlContext, DeviceSelection,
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
singletons like `InframeAvatarService`, **not** per-scope — last-used device and gyro calibration
have to survive a screen swap. `InframeCursorService` likewise. `ControlsSettingsView` registers
per-scope via `builder.RegisterView<T>(root, "controls-screen")` in `GameScope`/`MenuScope`/
`EditorScope`, exactly as `SettingsView` does.

## 10. UI

The Controls tab in `SettingsScreen.uxml` currently holds a single dropdown. It is replaced by a
button opening a dedicated `ControlsScreen`.

**`SettingsValues` must not be extended for this.** It is flat one-field-per-line by design —
`Services/Shared/CLAUDE.md` says outright to resist collapsing it into a reflection-driven loop —
whereas this screen needs a reorderable list and fields whose visibility depends on `Mode`. Hence a
separate `ControlsSettingsView`.

```
[Common]      Selection, ManualDevice, SwitchCooldown, Cursor*
[Priority]    reorderable list of six rows, drag or up/down buttons:
                [x] Keyboard & Mouse    [Absolute v]
                [x] Touchscreen         [Relative v]
                [ ] Gamepad             [Direction v]
                [-] Device Gyroscope    (not permitted here -> row disabled)
[Device]      expands for the selected row:
                base fields + device-unique fields + fields gated on Mode
                Contexts shown only where Capability has more than one bit
[Gamepad]     GamepadShared: Brand, GlyphStyle, DashButtons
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
| `Services.Shared/Tests/ControlDeviceResolverTests.cs` | Auto and Manual, empty candidate set, SwitchCooldown, the at-least-one-active invariant, corrupt-file fallback | `Normal` |
| `Services.Shared/Tests/AvatarControllerTests.cs` | chase without overshoot, dash ignoring the clamp, dash on a zero vector using `avatarAngle`, cooldown | `Normal` |
| `BulletHeroSDK/Tests/` | round trip of every new group, `Reset`/`Copy`/`Pull`/`Equals`, `[RuleEnumValid]` on each mode enum | `Hard` |

`Assets/Code/Services/Shared/Tests/` does not exist and has **no `.asmdef`**. Per Rule 5 create the
folder and the tests anyway, and ask the author to add `Services.Shared.Tests.asmdef` separately —
do not block the work on it.

## 12. Verified package facts and open assumptions

Verified by reading `Library/PackageCache/com.unity.inputsystem@21a28c3a6c83` (version 1.19.0):

1. **Gamepad touchpad position does not exist in this package.** `Plugins/DualShock/
   DualShockGamepad.cs` exposes `touchpadButton` (a `ButtonControl`) and nothing else; the file opens
   with `////TODO: speaker, touchpad`. `TouchControl` is referenced in 18 files, none of them under
   `Plugins/DualShock/`. This is why `PositionSource` is an enum carrying `RawHid` (a custom
   `InputControlLayout` over the raw report — the byte map is present but commented out at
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
   position written in the *previous* frame — `PlayerService.Tick` calls `Simulate` before firing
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

1. **PC, mouse.** Menu to level. Hold LMB — the avatar drives to the cursor and stops on it without
   jitter. Release — it stops (`AbsoluteRequireHold`). Dash on Space and on double click. Clear
   `AbsoluteRequireHold` — it follows without holding.
2. **PC, relative.** Set `KeyboardMouse.Mode = Relative`. An inframe cursor appears on the avatar,
   moves by mouse delta, the OS cursor is hidden. The cursor stops at the camera bounds instead of
   leaving them.
3. **PC, direction.** WASD behaves as before, no cursor, dash from the current angle.
4. **Letterbox.** Resize the window to 21:9 and to 4:3 — in Absolute mode the in-world cursor
   coincides with the OS cursor in both. This is the check for the `CameraMath` fix.
5. **Phone or Device Simulator.** Default is `Touchscreen.Relative`: drag anywhere and the avatar
   follows the virtual cursor; a second finger anywhere dashes. Switch to `Absolute` — the avatar
   sits under the finger offset by `FingerOffset`. Switch to `Direction` — joystick and dash button
   appear, and `Handedness` mirrors them.
6. **Gamepad.** Plug one in mid-level without opening a menu — `Auto` switches on the first press.
   Check both brands if available: glyphs and `DashButtons`. Unplug it — control returns to the
   keyboard rather than freezing.
7. **Priority and activity.** Clear every device but one — the last checkbox refuses to clear. Hand
   edit `PersistentData/settings` so every `Active` is false — the game starts on platform defaults
   and says so in `UserLogger`.
8. **Editor.** Open the in-game editor and drive the preview avatar. Cursor modes do not interfere
   with dragging gizmos or panning the viewport. Gameplay-only methods (gyro, touchpad) never
   activate there at all.
9. **Menu.** Mouse and touch always work. Gyro and touchpad have no effect on navigation.
