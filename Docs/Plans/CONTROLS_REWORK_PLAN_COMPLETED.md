# CONTROLS_REWORK_PLAN

## Context

Player feedback on the Controls tab after 1.0.0: the priority system is what everybody hates, the
gyroscope "does not work" (it zeroes itself on whatever pose the phone had at start, which is not
intuitive), dash/pause only work from the device that currently leads, and on a gamepad pause sits on
East (Back) while Start does nothing. The author decided:

1. **Priority + Auto/Manual selection are removed entirely.** Only the per-device Active checkboxes
   stay. Leader = last used device (recency, unchanged); the first frame and ties use
   `InputPlatformRules.GetDefaultPriority(platform)` from code.
2. **Movement comes from the leader; dash and pause work from ANY eligible device.**
3. **Gyro: no locality at all.** Rest pose = phone lying screen-up relative to absolute gravity.
   Removed: `CalibrateOnStart`, `Recalibrate()`, `TiltCenterX/Y`, `AxisMapping`, the gyro `Relative`
   mode, `MaxTiltAngle`. The driver reads the shared `Sensitivity`. Angles must stay correct when the
   screen orientation changes.
4. **Gamepad: Start = pause (toggle); every other button except Start/Select = dash.** The
   `DashButtons` setting goes away. East in-game = dash only; inside the pause window East still
   means Back (= resume), like every menu. **Manual Blink (`Interact`: pad North / keyboard E) is
   deleted** — the author never meant it to exist; North becomes dash via item 4. Automatic
   blinking stays.

All model changes land in ONE `UserSettings` bump (`ModelGenerations.Current` 2 -> 3, Rule 11).

## Stage 1 — Model, snapshot, migrator (BH.SDK)

Follow `Docs/VERSION-BUMP.md` "After release: the full procedure" and `Versions/README.md` exactly.

- `ModelGenerations.cs`: add the constant for 3 (name it for this change, e.g. `ControlsRework`),
  move `Current` onto it; raise `UserSettings`' `[ModelGeneration]` to it.
- Freeze V2: `Versions/V2/UserSettingsV2.cs` plus leaf snapshots (no attribute) for
  `ControlsSettings`, `CommonControlsSettings`, `GamepadControlsSettings`,
  `DeviceGyroControlsSettings`, and frozen copies of `DeviceSelection`, `GyroAxisMapping` and the
  old `DeviceGyroControlMode` (with `Relative`). Retype `Versions/V1/UserSettingsV1.Controls` to the
  V2 leaf snapshot (the V1 file's own header comment asks for exactly this).
- Migrator `Versions/V2/Migrations/UserSettingsV2ToV3.cs` (pattern: `V1/Migrations/UserSettingsV1ToV2.cs`):
  - drop `Priority`, `Selection`, `ManualDevice`, `DashButtons`, `CalibrateOnStart`, `TiltCenter*`,
    `AxisMapping`;
  - gyro `Mode == Relative` -> `Direction`;
  - gyro `MaxTiltAngle` folds into gyro `Sensitivity`: `sens = sin(DefaultTiltAngle) / sin(MaxTiltAngle)`
    (so a player who tuned the angle keeps the same feel), clamped to the Sensitivity rule range.
- Live model edits:
  - `Models/SettingGroups/ControlsSettings.cs` — remove `Priority`, `DefaultPriority()`,
    `SamePriority`, the ctor parameter; keep `[RuleAnyDeviceActive]`.
  - `CommonControlsSettings.cs` — remove `Selection`, `ManualDevice`.
  - `GamepadControlsSettings.cs` — remove `DashButtons` (keep the `GamepadButtonMask` enum, used by
    `ControlBindings`/`EditorEscapeService`).
  - `DeviceGyroControlsSettings.cs` — remove the five fields + `MaxTiltAngle`; gyro default
    `Sensitivity = 1` means today's 20°.
  - `Enums/Controls/Modes/DeviceGyroControlMode.cs` — remove `Relative`, KEEP `Absolute = 0`,
    `Direction = 2` (the cast to `ControlMode` via `GeneralMode` depends on the values).
  - Delete `Enums/Controls/DeviceSelection.cs`, `GyroAxisMapping.cs` (live copies only).
  - `Names.cs` — remove the dead keys (`Priority` :1377, `ManualDevice` :2113, `DashButtons` :2209,
    gyro keys :2211-2224). Read `Docs/NAMING.md` first.
  - `Services/Controls/ControlDeviceCatalog.cs:37` — DeviceGyro mask drops `Relative`.
  - `Rules/Attributes/Values/RuleControlPriorityAttribute.cs` — delete; `RuleAnyDeviceActiveAttribute`
    `FixInternal` (:47) walks the catalog order instead of `settings.Priority`. `ControlsRules.cs`
    — drop `MinTiltCenter`/`MaxTiltCenter`.
- Core `Models/Controls/InputPlatformRules.cs` — `ApplyDefaults` stops writing `Priority`;
  `GetDefaultPriority` stays (now the only order); :194 gyro Relative gone.
- Roslyn generators consume the model — run the `roslyn-rebuild` skill if generated code goes stale.
- Re-bake builtin levels / re-save BotCorpus only if the procedure says a `UserSettings` bump needs
  it (it is not a level domain — confirm in VERSION-BUMP.md, do not guess).

## Stage 2 — Resolver, dash/pause from any device, Blink removal (Services)

- `Services/Shared/Controls/ControlDeviceResolver.cs` — delete the Manual branch (:106-127) and
  `ControlFallbackReason.ManualDeviceUnavailable`; `ResolveAuto` walks
  `InputPlatformRules.GetDefaultPriority(_platform)`. Emergency path unchanged.
- `ControlService.cs`:
  - `GetInput` (:311-375): `DashPressed` = OR of `DashPressed` over ALL sampled eligible devices
    (`_samples`), not just the leader's. Movement still from the leader only.
  - **Dash must not count as use for recency** — otherwise pressing a pad button while the mouse
    leads hands the lead to a pad whose stick is at zero and the avatar stops. Verify what
    `HasInput`/`ReportUsage` (:449-461) include and exclude dash from it.
  - Check that a dash tap under the gyro's `AnyScreenTap` does not flip the leader to Touchscreen
    (was it guarded before? keep whatever guard exists).
  - Delete `RecalibrateGyro` (:280).
- `RootEntryPoint.cs:174-190` — drop the `manual-unavailable` case.
- `Drivers/GamepadDriver.cs:40` — dash mask = a constant "all buttons except Start|Select"
  (`GamepadButtonMask`), no setting. Triggers are fine through `wasPressedThisFrame`.
- **Pause on gamepad** (`Services/Game/Views/GameView.cs:222-245`, `GamePauseView.cs:93-116`,
  `Services/Shared/KeybindingsService.cs:86-92,271-281`):
  - `KeybindingsService` records the device of the current `Cancel` press (from the callback's
    `ctx.control.device`) before dispatching, exposed read-only (e.g. `CancelFromGamepad`).
  - `GameView`'s cancel-window handler ignores a Cancel coming from a gamepad (East = dash in game);
    Esc and the on-screen button unchanged.
  - Start opens pause in `GameView` and resumes in `GamePauseView` — poll
    `ControlBindings.WasPressed(GamepadButtonMask.Start, Gamepad.current)` in a tick, same pattern as
    `Services/GameEditor/Services/EditorEscapeService.cs`. East inside the pause window keeps
    resuming (unchanged Cancel window).
  - Guard: the Start press that opened pause must not also resume it the same frame.
- **Blink removal**: `AvatarController.Blink()` (:377) and the manual-blink time path; the three
  `InteractOnPerformedImpl` overrides (`GameAvatarService.cs:202`, `MenuAvatarService.cs:142`,
  `EditorAvatarService.cs:326`) and the base hook in `Services/Root/Utils/BaseAvatarService.cs`;
  `KeybindingsService`'s `Interact` lookup; the `Interact` action + its bindings in
  `Assets/Settings/InputSystem_Actions.inputactions` (:175 and bindings) — plain JSON, report the
  edit. Automatic blinking (`randomTimeBlink`) stays.

## Stage 3 — Gyro driver (`Services/Shared/Controls/Drivers/DeviceGyroDriver.cs`)

- Extract the pure math into a static `GyroTiltMath` (same folder) so it is testable:
  `float2 Tilt(float3 gravity, float sensitivity)`.
  - Input System already compensates gravity for screen orientation (`CompensateDirection` processor
    on GravitySensor/Accelerometer, `InputSettings.compensateForScreenOrientation` default true, no
    InputSettings asset overrides it) — so x/y arrive in SCREEN space for 0/90/180/270. Keep relying
    on it; add a one-time `BHLogger` warning if `InputSystem.settings.compensateForScreenOrientation`
    is ever false.
  - Face-up rest: `g = normalize(gravity)`; rest is `g ≈ (0,0,-1)`; tilt = `g.xy` (sine of the tilt
    per axis, screen-space). `span = sin(DefaultTiltAngle) / sensitivity`; `value = clamp(tilt / span, -1, 1)`.
    When `g.z > 0` (screen facing down) keep the direction of `g.xy`, magnitude saturated to 1.
  - Signs: right edge down -> +X, top edge down -> +Y (marble convention). **Verify on a device**;
    `InvertX/Y` remain for players who disagree.
- `SampleTilt` = `GyroTiltMath.Tilt` -> Smooth -> DeadZone -> Invert (order unchanged, :150-163).
- Delete `SampleAngularVelocity`, `MapAxes`, `_calibration/_calibrated/_recalibrateRequested`,
  `Recalibrate()`, the `Gyroscope` sensor enabling (Relative was its only user); `IsPresent` needs
  GravitySensor or Accelerometer only.
- Remove callers: `Services/Root/.../OrientationService.cs:274-299` (`TickCalibration` + fields + the
  call at :231); `EditorView.cs:112,294,557,560,1178` and `gyro-recalibrate` in
  `Assets/UI Toolkit/UXML/Editor/EditorScreen.uxml:145`.
- `ControlService.cs:371` — Relative sensitivity path no longer sees the gyro; gyro Sensitivity is
  consumed inside the driver only (do not apply it twice).

## Stage 4 — UI, localization, docs

- `Services/Root/Views/Controls/ControlsPriorityView.cs` + `ControlsPriorityPanel.uxml`: keep the
  device list (it is the device picker and hosts Active toggles with the keep-one-active guard,
  :207-224); remove drag/up/down reordering and `Settings.Priority` writes (:289). Rows ordered by
  `GetDefaultPriority`.
- `ControlsCommonView.cs:23-73` — remove Selection/ManualDevice dropdowns.
- `ControlsGamepadView.cs:40-41` — remove dash chips; show a read-only line "Dash: any button · Pause: Start".
- `ControlsDeviceGyroView.cs` — remove axis, calibrate, centre X/Y, tilt; Sensitivity comes from the
  shared `ControlsDeviceView` (make sure it is shown for the gyro in Absolute/Direction).
- Localization (use `localization-sync` skill, read `Assets/Addressables/CLAUDE.md` first): remove
  keys `settings_controls-common_selection`, `-manual-device`, `settings_controls-priority_priority`,
  `settings_controls-device-gyro_gyro-{axis,calibrate,center-x,center-y,tilt}`,
  `settings_controls-gamepad_dash-buttons`, `enum_device-selection_*`, `enum_gyro-axis-mapping_*`,
  `enum_control-mode` gyro-relative if separate, `root_controls_manual-unavailable`,
  `rule_control_priority`, `editor_gyro-recalibrate_tooltip`; add the gamepad info line; en + ru.
- Docs:
  - `DocsPublic/{en,ru}/docs/1_game/3_controls.md` — remove priority/Manual; gamepad: dash any
    button, pause Start; gyro: rest = lying flat screen-up, Sensitivity, no calibration, Direction/
    Absolute only. Use DocsPublic's `bullet-hero-text-style` + `compare-translations` skills.
  - `Assets/Code/Services/Shared/Controls/CLAUDE.md`, `Docs/Architecture/KEYBINDINGS.md` (Interact
    gone; Cancel from a pad no longer pauses the game), `Services/Shared/CLAUDE.md` (Interact line),
    `Services/Game/CLAUDE.md` (priority view mention).
  - `Docs/Issues/CONTROLS_HISTORY.md` — append a section: priority removed (why: players), gyro
    calibration removed (locality not intuitive), gyro Relative removed (drift, no absolute up).

## Tests

- Update: `Core/Tests/InputPlatformRulesTests.cs`, `Services/Shared/Tests/ControlDeviceResolverTests.cs`
  (delete Manual cases), `BH.SDK/Tests/ControlsSettingsTests.cs`, `MockData.cs`,
  `Rules/RuleAnyDeviceActiveTests.cs`, `Rules/RuleCoverageTests.cs`; delete `RuleControlPriorityTests.cs`.
- New (with `[Author]` + two `[Category]`, `.claude/rules/tests.md`):
  - `UserSettingsV2ToV3` migration test (Relative->Direction, MaxTiltAngle->Sensitivity, dropped fields).
  - `GyroTiltMathTests` — flat = zero; ±DefaultTiltAngle per axis = ±1 at sens 1; sens 2 saturates at
    half the angle; face-down saturates; four orientation-compensated inputs give the same screen result.
  - `ControlService` dash-from-non-leader + dash-does-not-change-leader (if the service is testable
    headless; otherwise cover via the resolver).
- Run: SDK headless (`dotnet test` on BH.SDK.csproj), then Pinpoint assemblies via unity-mcp
  (refresh + wait for domain reload first), plus `ModelGenerationsTests`,
  `VersionedTypeRegistryTests`, `EnvelopeShapeTests`.

## Manual verification (author)

1. Old `settings.json` (gen 2, gyro Relative, custom MaxTiltAngle, Manual=Gamepad) -> launch -> loads,
   file rewritten as gen 3, gyro Direction, no warnings.
2. Settings -> Controls: no priority reordering, no Auto/Manual, gamepad shows the info line, gyro
   panel has only mode/sensitivity/deadzone/smoothing/invert/dash.
3. PC game: mouse leads; press pad A/B/X/Y/LB/RB/LT/RT -> dash each time, mouse keeps leading;
   pad Start -> pause, Start -> resume; in pause East -> resume; in game East -> dash, no pause;
   keyboard E does nothing; Esc pauses.
4. Phone: flat screen-up -> avatar still; tilt right/up -> moves right/up; rotate to landscape and
   both landscapes -> directions still match screen; Sensitivity slider changes the tilt needed.
5. Editor: no gyro recalibrate button; editor preview avatar still steers.

## Execution record (2026-09-28)

Executed in one session, alongside two others. Deviations, each agreed or factual:

- **Generation 2, not 3.** `UserSettings` generation 2 (`ModelGenerations.Tutorial`) was still
  unreleased and being built by a parallel session (tutorial flag, `cursor_return`); the author chose
  to fold this change into it. So the snapshots are `Versions/V1/` leaves (`GamepadControlsSettingsV1`,
  `DeviceGyroControlsSettingsV1`, frozen enums `DeviceSelectionV1`/`GyroAxisMappingV1`/
  `DeviceGyroControlModeV1`) and the migrator is the existing `UserSettingsV1ToV2`, extended.
- **Names fragments** left without a user are kept with the file's own "kept in the key vocabulary"
  note rather than deleted; only the composite keys went.
- **The gamepad info line reuses `settings_controls-gamepad_dash-buttons`** (its label element, its
  id) with new text, and the device list title reuses `settings_controls-priority_priority` as
  "Devices" - no id churn in UXML.
- **Start is polled in `GameView`**, not split across `GameView`/`GamePauseView`: `IViewManager`
  exposes only `IsVisible`/`Show`/`Hide`, and one tick deciding both directions is what stops the
  press that opened the pause from also closing it.
- **Removed keys**: out of the YAML first, then out of the table with `Remove Keys Missing From YAML`
  once the author allowed it (15 keys - these 14 plus the parallel session's `cursor-return`).
- A parallel session's `Services.Sandbox` also overrode the removed `InteractOnPerformedImpl`; that
  override was deleted too.

Verified: SDK headless 2239/2239; `Services.Shared.Tests` + `Core.Tests` (categories 1-4) 1876/1876.
Not verified: anything on a device - the gyro's sign convention and the pad's Start/East behaviour are
the author's manual checklist above.
