using System;
using System.Collections.Generic;
using BH.Core.Models.Controls;
using BH.Core.Utils;
using BH.GamePlayer;
using BH.GamePlayer.Utils;
using BH.SDK.Models.Enums.Controls;
using BH.SDK.Models.Enums.Controls.Modes;
using BH.SDK.Models.SettingGroups;
using BH.SDK.Models.SettingGroups.Controls;
using BH.SDK.Services.Controls;
using BH.Services.Shared.Avatars;
using BH.Services.Shared.Controls.Drivers;
using BH.SDK.Transforms;
using UniRx;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.UIElements;
using MouseButton = BH.SDK.Models.Enums.Controls.MouseButton;

namespace BH.Services.Shared.Controls
{
    // The control core's front door: everything above it (the avatar services, the on-screen controls,
    // the settings screen) asks this one type, and everything below it (four drivers, the resolver, the
    // cursor math) is reached from nowhere else.
    //
    // A root-lifetime singleton, deliberately. Two pieces of state have to survive a screen swap or the
    // feature stops working the way it reads: which device was used most recently (a pad used in the
    // menu must still be leading when the level starts) and a gyro's calibration (recalibrating on every
    // screen would move the neutral point to wherever the phone was during a loading screen).
    //
    // Every ACTIVE driver is sampled every frame, and exactly one of them steers. Sampling all of them
    // is what makes hot switching possible without a menu; steering with one is what stops two modes
    // from fighting over one avatar. See ControlDeviceResolver for how the one is chosen.
    //
    // These settings steer the AVATAR, wherever it lives - the game screen or the editor's preview. The
    // menu and the editor drive themselves through their own pointer/focus/shortcut handling and never ask
    // this service anything, which is why there is no per-scene gate here any more.
    //
    // Sampling is lazy and cached per frame rather than driven by a Tick: the avatar services run off
    // PlayerService.LevelSimulated, and a Tick-driven sample would either run before or after that
    // depending on VContainer's registration order - one frame of lag that shows up as cursor lag on
    // exactly one screen.

    /// <summary>
    /// Reads every active input device each frame and resolves one <see cref="AvatarInput"/> per scene.
    /// </summary>
    public class ControlService : IDisposable
    {
        private readonly GameData _gameData;
        private readonly LevelPlayer _player;
        private readonly Camera _camera;
        private readonly PanelSettings _panel;

        private readonly ControlDeviceResolver _resolver;
        private readonly Dictionary<ControlDevice, IControlDriver> _drivers = new();
        private readonly Dictionary<ControlDevice, ControlSample> _samples = new();
        private readonly Dictionary<ControlDevice, ControlSample> _previousSamples = new();

        private readonly Subject<ControlLeadChange> _leadChanged = new();
        private readonly CompositeDisposable _disposables = new();

        private VisualElement _uiRoot;
        private VisualElement _uiSurface;
        private readonly HashSet<int> _swallowedPointers = new();
        private KeyBindingMask _claimedKeys;
        private MouseButton? _holdButtonOverride;
        private int _sampledFrame = -1;
        private int _reportedFrame = -1;
        private int _steeredFrame = -1;

        private float2 _cursorTarget;
        private float2 _avatarPosition;
        private float _cursorRadius;
        private bool _hasCursor;

        // WHETHER A CURSOR EXISTS AND WHERE IT WAS LEFT ARE TWO QUESTIONS. _hasCursor is the first:
        // it goes false the moment nothing is steering with one - a Direction-mode device taking the
        // lead, a damage window hiding it - and that is what the cursor is DRAWN off. This is the
        // second, and it survives all of that: it is only ever cleared by a session reset, i.e. by a
        // level start, a respawn or a settings change.
        //
        // Keeping them apart is what fixed relative touch steering on a phone. A phone ships with the
        // gyro active beside the touchscreen (InputPlatformRules), and a gyro is a Direction device,
        // so tilting the phone at all - which a thumb dragging across it does constantly - takes the
        // lead for a frame, drops the cursor, and hands it back on the next press as a cursor being
        // BORN. Under Common.CursorRecenter (on by default) that birth is on the avatar, so every
        // new press restarted the drag from under the player instead of continuing from where the
        // cursor stood.
        private bool _cursorKnown;
        private ControlDevice? _cursorOwner;

        // The rect the previous GetInput resolved against. A relative cursor is a WORLD point that a
        // delta is added to, so a camera moving under a held drag left it behind in the world and it
        // slid across the screen - while an absolute one, re-resolved against the view every frame,
        // stayed under the pointer. Carrying the previous target from this rect into the current one
        // gives relative the same screen anchoring.
        private RectTransform2D _lastView;
        private bool _lastViewKnown;
        private CursorDamageGate _damageGate;

        /// <summary> Which device is currently steering, and when that changes. </summary>
        public IObservable<ControlLeadChange> LeadChanged => _leadChanged;

        /// <summary> Raised when the settings could not be honoured as written - a pinned device that
        /// vanished, or no eligible device at all. Consumed by the root layer, which shows it to the
        /// player. </summary>
        public IObservable<ControlFallbackReport> Fallbacks => _resolver.Fallbacks;

        public PlatformKind Platform => _resolver.Platform;

        // A cursor exists only while something is STEERING with it, which is why this is a per-frame
        // answer and not a stored flag. A stored one outlives what made it true: the editor's preview
        // avatar is toggled off, or a level ends and the game's avatar is destroyed, and nothing in
        // either path is obliged to tell this service - so the cursor went on being drawn, alone, over a
        // level with no player in it. Asking whether an avatar wanted input recently needs no such
        // bookkeeping and cannot be forgotten in a new path.
        //
        // Recently, not this frame: InframeCursorService draws from Tick and the avatar services steer
        // from PlayerService.LevelSimulated, and VContainer does not order those two - a strict
        // same-frame test would blink the cursor on whichever screen happens to run them the other way
        // round.

        /// <summary> The in-world cursor's position, and whether there is one at all this frame. Read by
        /// InframeCursorService, which draws it. </summary>
        public bool HasCursor => _hasCursor && Time.frameCount - _steeredFrame <= 1;

        public float2 CursorTarget => _cursorTarget;

        public ControlService(GameData gameData, LevelPlayer player, Camera camera, PanelSettings panel)
        {
            _gameData = gameData;
            _player = player;
            _camera = camera;
            _panel = panel;

            // `UnityEngine.Device.Application`, NOT `UnityEngine.Application`, and that one word is
            // the whole Device Simulator story. The simulator shims the Device.* wrappers and only
            // those, so this reads Mobile while a phone is being simulated and Desktop otherwise;
            // outside the editor the wrapper forwards to the real property and costs nothing. It is
            // resolved once, here, so every per-platform answer downstream - which devices are
            // permitted, whether the orientation dropdown is a control or a readout, whether the
            // display settings are live - follows the simulated device rather than the host machine.
            _resolver = new ControlDeviceResolver(
                InputPlatformRules.Resolve(UnityEngine.Device.Application.isMobilePlatform));
            _resolver.LeadChanged.Subscribe(OnLeadChanged).AddTo(_disposables);

            Register(new KeyboardMouseDriver());
            Register(new TouchscreenDriver());
            Register(new GamepadDriver());
            Register(new DeviceGyroDriver());
        }

        public void Dispose()
        {
            foreach (var driver in _drivers.Values)
                driver.Dispose();
            _drivers.Clear();

            _disposables.Dispose();
            _leadChanged.Dispose();
            _resolver.Dispose();
        }

        // The screen currently on top, so a pointer driver can tell "the player is steering" from "the
        // player is pressing a button". Set from RootChildService, which is the one place every screen's
        // document passes through, and cleared by whichever screen owns it at teardown - a stale root
        // outliving its screen would gate the next one against a dead tree.

        /// <summary> Hands this service the live screen's UI root, whose game surface it resolves once
        /// - the tree is built before this runs, and a screen never grows a second surface. </summary>
        public void SetUiRoot(VisualElement root)
        {
            if (_uiRoot != null) UnhookSecondFinger(_uiRoot);

            _uiRoot = root;
            _uiSurface = ControlPointerGuard.FindSurface(root);

            if (root != null) HookSecondFinger(root);
        }

        /// <summary> Drops the root again, if it is still the one that was set. </summary>
        public void ClearUiRoot(VisualElement root)
        {
            if (!ReferenceEquals(_uiRoot, root)) return;

            UnhookSecondFinger(root);
            _uiRoot = null;
            _uiSurface = null;
        }

        // A SECOND FINGER WHILE THE FIRST ONE STEERS IS A DASH, WHEREVER IT LANDS - over the sandbox's
        // side panel, the tutorial card, the game's pause glyph. The touch driver already dashes on it,
        // since it reads the Input System one layer below UI Toolkit; what went wrong was the UI ALSO
        // taking the press: a thumb reaching for a dash while the panel was open pressed a chip or a tab
        // instead, and the tutorial could not be closed to make room. So while a steering finger is
        // down, every other finger's pointer events are swallowed at the root, in the trickle-down
        // phase, before any element sees them - a whole gesture, down to its up, so no click or swipe
        // is ever half-delivered.
        //
        // In-game only, the same gate the mouse's dash button uses: a screen that overrode the hold
        // button (the level editor) owns the pointer. And only while an avatar is actually asking for
        // input (_steeredFrame), so a paused game - whose window a player may tap with a thumb still
        // resting on the glass - gets its presses.

        private void HookSecondFinger(VisualElement root)
        {
            root.RegisterCallback<PointerDownEvent>(OnUiPointerDown, TrickleDown.TrickleDown);
            root.RegisterCallback<PointerMoveEvent>(OnUiPointerMove, TrickleDown.TrickleDown);
            root.RegisterCallback<PointerUpEvent>(OnUiPointerUp, TrickleDown.TrickleDown);
            root.RegisterCallback<PointerCancelEvent>(OnUiPointerCancel, TrickleDown.TrickleDown);
            root.RegisterCallback<ClickEvent>(OnUiClick, TrickleDown.TrickleDown);
        }

        private void UnhookSecondFinger(VisualElement root)
        {
            root.UnregisterCallback<PointerDownEvent>(OnUiPointerDown, TrickleDown.TrickleDown);
            root.UnregisterCallback<PointerMoveEvent>(OnUiPointerMove, TrickleDown.TrickleDown);
            root.UnregisterCallback<PointerUpEvent>(OnUiPointerUp, TrickleDown.TrickleDown);
            root.UnregisterCallback<PointerCancelEvent>(OnUiPointerCancel, TrickleDown.TrickleDown);
            root.UnregisterCallback<ClickEvent>(OnUiClick, TrickleDown.TrickleDown);
            _swallowedPointers.Clear();
        }

        private void OnUiPointerDown(PointerDownEvent evt)
        {
            if (evt.pointerType != UnityEngine.UIElements.PointerType.touch || !SecondFingerDashes()) return;

            _swallowedPointers.Add(evt.pointerId);
            evt.StopImmediatePropagation();
        }

        private void OnUiPointerMove(PointerMoveEvent evt)
        {
            if (_swallowedPointers.Contains(evt.pointerId)) evt.StopImmediatePropagation();
        }

        private void OnUiPointerUp(PointerUpEvent evt)
        {
            if (_swallowedPointers.Remove(evt.pointerId)) evt.StopImmediatePropagation();
        }

        private void OnUiPointerCancel(PointerCancelEvent evt)
        {
            if (_swallowedPointers.Remove(evt.pointerId)) evt.StopImmediatePropagation();
        }

        private void OnUiClick(ClickEvent evt)
        {
            if (_swallowedPointers.Contains(evt.pointerId)) evt.StopImmediatePropagation();
        }

        /// <summary> Whether a touch landing now is a second-finger dash rather than a press on the UI:
        /// the touchscreen dashes on a second finger, an avatar is steering this frame, and a finger
        /// that came down on the game is holding it. </summary>
        private bool SecondFingerDashes()
        {
            if (_holdButtonOverride.HasValue) return false;
            if (Time.frameCount - _steeredFrame > 1) return false;

            var touch = Settings?.Touchscreen;
            if (touch == null || !touch.Active || !touch.DashOnSecondFinger) return false;

            return _drivers.TryGetValue(ControlDevice.Touchscreen, out var driver)
                   && driver is TouchscreenDriver touchscreen
                   && touchscreen.HoldsSteeringFinger();
        }

        // A screen that owns a key owns it outright: the level editor's Space is play/pause, and a Space
        // dash on that one screen would make one press do two unrelated things. Claiming is how the
        // conflict is resolved WHERE it exists - the alternative was dropping Space from the shipped dash
        // keys, which takes the key away from every player because of one screen.

        /// <summary> Marks keys as belonging to the current screen, so no driver reads them as input. </summary>
        public void ClaimKeys(KeyBindingMask keys) => _claimedKeys |= keys;

        /// <summary> Hands them back. Always paired with <see cref="ClaimKeys"/> by the screen that took
        /// them - this service outlives every screen. </summary>
        public void ReleaseKeys(KeyBindingMask keys) => _claimedKeys &= ~keys;

        // The mouse-button counterpart of ClaimKeys, and it moves rather than removes for one reason: a
        // claimed key leaves the player with the rest of their dash keys, while the hold button is the
        // ONLY way Absolute mode steers - taking it away would leave the editor's preview avatar with no
        // mouse control at all. The level editor's primary button pans, selects and drags gizmos, so
        // steering moves to the other one for as long as that screen is up.
        //
        // Not a settings write: the authored button is what the GAME uses, and a screen-scoped override
        // must never reach the save file or the settings screen showing it.

        /// <summary> Points steering's hold at another button for as long as the current screen needs the
        /// authored one for itself. </summary>
        public void OverrideHoldButton(MouseButton button) => _holdButtonOverride = button;

        /// <summary> Hands the authored button back. Always paired with <see cref="OverrideHoldButton"/>
        /// by the screen that took it - this service outlives every screen. </summary>
        public void ClearHoldButtonOverride() => _holdButtonOverride = null;

        /// <summary> Adds a driver, replacing any previous one for the same device. Tests and later
        /// phases (the gyro/touchpad drivers) use this; the three shipped ones are registered in the
        /// constructor. </summary>
        public void Register(IControlDriver driver)
        {
            if (driver == null) return;

            if (_drivers.TryGetValue(driver.Device, out var existing) && existing != driver)
                existing.Dispose();

            _drivers[driver.Device] = driver;
        }

        /// <summary> This frame's sample for one device, if it was sampled at all. Read by the on-screen
        /// controls, which draw what the touch driver is actually reading rather than tracking the same
        /// gesture a second time. </summary>
        public bool TryGetSample(ControlDevice device, out ControlSample sample)
            => _samples.TryGetValue(device, out sample);

        // A sample carries a deflection, not a place on the screen - Direction mode has no cursor by
        // construction (see ControlSample) - so where the stick is CENTRED cannot travel that way, and a
        // dynamic origin is the one number the view cannot recompute: it is the finger's own down point,
        // which only the driver tracks. Reached by casting the driver.

        /// <summary> Where the on-screen stick is centred right now, in screen fractions, while a finger
        /// is holding it. Read by the on-screen controls, which draw the base there. </summary>
        public bool TryGetTouchStickOrigin(out float2 originFraction)
        {
            originFraction = default;

            return _drivers.TryGetValue(ControlDevice.Touchscreen, out var driver)
                   && driver is TouchscreenDriver touchscreen
                   && touchscreen.TryGetStickOrigin(out originFraction);
        }

        /// <summary> Whether a device can be read right now - the runtime gate of the three. </summary>
        public bool IsPresent(ControlDevice device)
            => _drivers.TryGetValue(device, out var driver) && driver.IsPresent;

        /// <summary> Whether a device passes every gate. Drives the settings screen's live readout. </summary>
        public bool IsEligible(ControlDevice device) => _resolver.IsEligible(Settings, device, IsPresent);

        /// <summary> Which device is steering right now, or null when nothing can. </summary>
        public ControlDevice? ActiveDevice()
        {
            EnsureSampled();
            return _resolver.Resolve(Settings, IsPresent);
        }

        /// <summary> The mode the leading device is in, or null when there is no leading device. </summary>
        public ControlMode? ActiveMode()
        {
            var device = ActiveDevice();
            if (!device.HasValue) return null;

            var settings = Settings;
            return settings?.GetDevice(device.Value).GeneralMode;
        }

        /// <summary> Drops per-session state: recency, the cursor, and every driver's own. Called on
        /// level start and whenever the control settings change. </summary>
        public void ResetSession()
        {
            _resolver.Reset();
            _sampledFrame = -1;
            _reportedFrame = -1;
            _steeredFrame = -1;
            _hasCursor = false;
            _cursorKnown = false;
            _cursorOwner = null;
            _lastViewKnown = false;
            _damageGate.Reset();

            foreach (var driver in _drivers.Values)
                driver.Reset();
        }

        // Steering and dashing are asked of different devices. Movement comes from the leader alone,
        // since two devices in two modes cannot be summed into one cursor; a dash is a single edge with
        // no mode at all, so it is honoured from EVERY eligible device - a pad button dashes while the
        // mouse steers, a tap dashes while the gyro does. What a dash never does is take the lead (see
        // ControlSample.HasInput), or the press would hand steering to a device resting at zero.

        /// <summary>
        /// One frame of avatar control. Safe to call more than once per frame - the devices are sampled
        /// once and the answer is derived from that. <paramref name="cursorRadius"/> is the avatar's own
        /// collision radius, which the cursor is clamped by - see <see cref="ResolveCursor"/>.
        /// <paramref name="inDamage"/> is the avatar's knockback window - see <see cref="CursorDamageGate"/>.
        /// </summary>
        public AvatarInput GetInput(float2 avatarPosition, float cursorRadius = 0f, bool inDamage = false)
        {
            var input = Steer(avatarPosition, cursorRadius, inDamage);
            return !input.DashPressed && AnyDash() ? input.WithDash() : input;
        }

        private bool AnyDash()
        {
            foreach (var sample in _samples.Values)
                if (sample.Valid && sample.DashPressed) return true;
            return false;
        }

        private AvatarInput Steer(float2 avatarPosition, float cursorRadius, bool inDamage)
        {
            var settings = Settings;
            if (settings == null) return AvatarInput.None;

            _avatarPosition = avatarPosition;
            _cursorRadius = cursorRadius;
            _steeredFrame = Time.frameCount;

            EnsureSampled();
            ReportUsage();

            var device = _resolver.Resolve(settings, IsPresent);
            if (!device.HasValue)
            {
                _hasCursor = false;
                _damageGate.Reset();
                return AvatarInput.None;
            }

            if (!_samples.TryGetValue(device.Value, out var sample) || !sample.Valid)
            {
                _hasCursor = false;
                _damageGate.Reset();
                return AvatarInput.None;
            }

            // A pointer is physically over the view, so it resolves against the view. A stick or a tilt
            // is a normalized deflection with no place on the screen at all, and what it means by "full
            // right" is the edge of the PLAY FIELD - if it resolved against the view, releasing a stick
            // in a panned-away editor would park the cursor in the middle of whatever the author happens
            // to be looking at rather than in the middle of the level.
            //
            // Recorded on every frame that reaches here, idle and damaged ones included, so the carry
            // below only ever spans one frame of camera motion - a rect kept from before a pause in the
            // drag would throw the cursor by everything the camera did during it.
            var view = IsPointer(device.Value) ? ViewRect : ClampRect;
            var previousView = _lastView;
            var previousViewKnown = _lastViewKnown;
            _lastView = view;
            _lastViewKnown = true;

            // Asked BEFORE the idle branch below, which is not an ordering detail: RestCursor may park
            // the cursor on the avatar and report one as existing, so a gate
            // consulted after it would hide a cursor that has already been announced this frame.
            var stage = _damageGate.Step(inDamage, sample.Mode, IsPointer(device.Value), sample.HasPayload);
            if (stage != CursorDamageStage.Pass) return DamagedCursor(device.Value, stage, sample);

            var group = settings.GetDevice(device.Value);

            if (!sample.HasPayload) return RestCursor(device.Value, group, sample);

            return sample.Mode switch
            {
                ControlMode.Absolute => ResolveCursor(device.Value, group, settings,
                    CursorResolver.ResolveAbsolute(sample.Absolute, view), sample.DashPressed),

                ControlMode.Relative => ResolveCursor(device.Value, group, settings,
                    CursorResolver.ResolveRelative(
                        RelativeOrigin(device.Value, settings, previousView, previousViewKnown, view),
                        sample.Delta, group.Sensitivity, view), sample.DashPressed),

                _ => ResolveDirection(sample),
            };
        }

        private ControlsSettings Settings => _gameData?.Settings?.Controls;

        // Two rects, and the whole reason a cursor works in the editor at all is that they are allowed to
        // disagree. A sample is normalized to what the player is LOOKING at, so it resolves against the
        // real Unity camera - which in the game is the level camera copied onto it every tick, and in the
        // editor is a freely panned and zoomed view of the same world. Resolving against the level camera
        // instead put the cursor wherever the level camera happens to be pointing, which in the editor is
        // nowhere near the mouse.
        //
        // The clamp is the other one, deliberately: the avatar is bounded by the LEVEL camera (see
        // BaseAvatarService.ClampToCameraView), so a cursor outside it is a target the avatar can never
        // reach. In the game the two rects coincide and nothing is lost.

        /// <summary> The world rect the player is looking through - the real camera. Falls back to the
        /// level camera when there is no Unity camera to read. </summary>
        private RectTransform2D ViewRect
        {
            get
            {
                if (_camera == null) return ClampRect;

                var transform = _camera.transform;
                var position = (float2)(Vector2)transform.position;

                return new RectTransform2D(position, math.radians(transform.eulerAngles.z),
                    _camera.GetCameraSize());
            }
        }

        /// <summary> The world rect the cursor may not leave - the level camera, the same one the avatar
        /// itself is clamped to. </summary>
        private RectTransform2D ClampRect => _player.LevelFrameState.FrameInstances.CameraTransform;

        /// <summary> Whether this device points AT the screen (its sample has a place on it) rather than
        /// deflecting a control that has none. </summary>
        private static bool IsPointer(ControlDevice device)
            => device is ControlDevice.KeyboardMouse or ControlDevice.Touchscreen;

        private void EnsureSampled()
        {
            var frame = Time.frameCount;
            if (frame == _sampledFrame) return;

            _sampledFrame = frame;

            _previousSamples.Clear();
            foreach (var pair in _samples)
                _previousSamples[pair.Key] = pair.Value;
            _samples.Clear();

            var settings = Settings;
            if (settings == null) return;

            var data = new ControlContextData(settings, ViewRect, _avatarPosition,
                _cursorTarget, Time.deltaTime, _camera, _panel, _uiSurface, _claimedKeys,
                _holdButtonOverride);

            foreach (var device in ControlDeviceCatalog.Devices)
            {
                if (!_drivers.TryGetValue(device, out var driver)) continue;
                if (!_resolver.IsEligible(settings, device, IsPresent)) continue;

                _samples[device] = driver.Sample(data);
            }
        }

        // Usage is recorded HERE and not in EnsureSampled, because sampling happens for two different
        // reasons and only one of them is the player playing: the settings screen's live readout asks
        // ActiveDevice() every frame, and the menu's own pointer is not a control input at all. Reporting
        // from GetInput means "the last device used" answers about the GAME - the mouse that navigated a
        // menu or clicked through the settings tab never enters the count, which is exactly what the
        // readout is asked to show.
        private void ReportUsage()
        {
            if (_reportedFrame == _sampledFrame) return;
            _reportedFrame = _sampledFrame;

            foreach (var pair in _samples)
            {
                // Recency is measured on real intent, not on a device merely answering: an untouched pad
                // reports a valid, zero sample every frame and must never count as recently used.
                if (pair.Value.HasInput || AbsoluteMoved(pair.Key, pair.Value))
                    _resolver.ReportUsed(pair.Key, Time.unscaledTime);
            }
        }

        // The movement half of "was this device used", which ControlSample cannot answer on its own -
        // see its comment above HasInput. The threshold is noise rejection, not a dead zone: a stick
        // resting a hair outside its own dead zone still wobbles, and one wobble must not be enough to
        // take the lead away from the device the player is actually holding.
        private const float AbsoluteMoveThreshold = 0.004f;

        private bool AbsoluteMoved(ControlDevice device, in ControlSample sample)
        {
            if (sample.Mode != ControlMode.Absolute || !sample.HasPayload) return false;
            if (!_previousSamples.TryGetValue(device, out var previous) || !previous.HasPayload) return false;

            return math.lengthsq(sample.Absolute - previous.Absolute)
                   > AbsoluteMoveThreshold * AbsoluteMoveThreshold;
        }

        // Only a cursor this device is still holding moves with the camera. One that was left behind -
        // another device leading, a damage window hiding it - is a point the avatar was walking to, and
        // resumes there in the world, exactly as an absolute cursor left at rest does.

        /// <summary> <see cref="CursorOrigin"/>, carried from the previous frame's rect into this one's so
        /// a relative cursor keeps its place on screen while the camera moves. </summary>
        private float2 RelativeOrigin(ControlDevice device, ControlsSettings settings,
            in RectTransform2D previousView, bool previousViewKnown, in RectTransform2D view)
        {
            var origin = CursorOrigin(device, settings);
            if (!previousViewKnown || !_hasCursor || _cursorOwner != device) return origin;

            return CursorResolver.CarryWithCamera(origin, previousView, view);
        }

        private float2 CursorOrigin(ControlDevice device, ControlsSettings settings)
        {
            if (_hasCursor && _cursorOwner == device) return _cursorTarget;

            // A cursor this session has never had is born on the avatar rather than at the world
            // origin, which is where a float2 starts and is nowhere in particular. Common
            // .CursorRecenter is what makes that a choice; nothing else in the service reads it.
            if (!_cursorKnown) return settings.Common.CursorRecenter ? _avatarPosition : _cursorTarget;

            // A cursor this session HAS had resumes where it was left, whatever took the lead in
            // between - see _cursorKnown. Recentring here instead is what made every new press in
            // relative touch mode restart the drag from under the avatar.
            return _cursorTarget;
        }

        // An idle frame means the device was read and had nothing to say - a released hold button, a
        // lifted finger, an untouched stick. What it must NOT mean is the sample's own zero: resolving
        // that puts the cursor at the centre of the camera and drags the avatar there.
        //
        // What letting go does is the pointer group's own CursorReturn, and the two answers are both
        // real control schemes. On, the cursor snaps back onto the avatar exactly as it does after a
        // hit (DamagedCursor), so releasing is a hard stop - the mouse default, since a mouse player
        // lets go TO stop. Off, the cursor stays where it was left and the avatar walks on to it, and
        // only a hit moves it - the touchscreen default, since a finger lifts to reposition far more
        // often than to stop. Generation 1 had one shared switch, off for everyone, which playtests
        // read as a bug on a mouse (Docs/Issues/CONTROLS_HISTORY.md).

        /// <summary> This frame's input for a device that reported no payload: nothing but the dash, and
        /// either a cursor returned onto the avatar (the avatar stops) or the one left where it was
        /// (the avatar walks on to it) - see <c>CursorReturn</c> on the pointer groups. </summary>
        private AvatarInput RestCursor(ControlDevice device, BaseDeviceControlsSettings group,
            in ControlSample sample)
        {
            // A Direction-mode device has no cursor at all, idle or not.
            if (sample.Mode == ControlMode.Direction) return ResolveDirection(sample);

            if (ReturnsCursor(group))
            {
                _cursorTarget = _avatarPosition;
                _hasCursor = true;
                _cursorKnown = true;
                _cursorOwner = device;

                return AvatarInput.FromDirection(float2.zero, sample.DashPressed);
            }

            if (!_hasCursor || _cursorOwner != device)
                return AvatarInput.FromDirection(float2.zero, sample.DashPressed);

            // Re-clamped rather than replayed: the level camera moves and the avatar's own radius is
            // animated, so a target that was inside the allowed region when the gesture ended can be
            // outside it a second later - and then the avatar walks to it, the service's own clamp
            // pushes it back, and the two fight frame by frame.
            _cursorTarget = CollisionUtils.ClampCircleInRect(_cursorTarget, _cursorRadius, ClampRect);

            return AvatarInput.FromTarget(_cursorTarget, sample.DashPressed);
        }

        /// <summary> Whether releasing this device's pointer returns the cursor onto the avatar. Only
        /// the two pointer groups carry the switch; a stick or a tilt has no gesture to let go of in
        /// cursor mode, and keeps the hard stop. </summary>
        private static bool ReturnsCursor(BaseDeviceControlsSettings group) => group switch
        {
            KeyboardMouseControlsSettings mouse => mouse.CursorReturn,
            TouchscreenControlsSettings touch => touch.CursorReturn,
            _ => true,
        };

        // The target is PINNED to the avatar for as long as the cursor is suppressed, rather than frozen
        // where the hit found it, and that one line is what makes both ways out of the window land under
        // the player without either needing a case of its own: stage 3 hands this same value back, and a
        // player who grabs the cursor mid-knockback resolves Relative from it too (CursorOrigin reads it
        // whichever way Common.CursorRecenter is set, since both of its answers are the avatar here).
        //
        // The dash is deliberately still forwarded. Nothing comes of it this frame - the knockback
        // outranks a dash in AvatarController.GetTargetMove - but swallowing it here would make the
        // cursor's own state decide whether a button press was read at all, which is not this type's
        // question to answer.

        /// <summary> This frame's input while the avatar is in its knockback window: no cursor to steer
        /// with (<see cref="CursorDamageStage.Hidden"/>), or the cursor coming back under the avatar
        /// (<see cref="CursorDamageStage.Restore"/>, stage 3). </summary>
        private AvatarInput DamagedCursor(ControlDevice device, CursorDamageStage stage,
            in ControlSample sample)
        {
            _cursorTarget = CollisionUtils.ClampCircleInRect(_avatarPosition, _cursorRadius, ClampRect);
            _cursorKnown = true;

            if (stage == CursorDamageStage.Hidden)
            {
                _hasCursor = false;
                _cursorOwner = null;

                return AvatarInput.FromDirection(float2.zero, sample.DashPressed);
            }

            _hasCursor = true;
            _cursorOwner = device;

            return AvatarInput.FromTarget(_cursorTarget, sample.DashPressed);
        }

        private AvatarInput ResolveCursor(ControlDevice device, BaseDeviceControlsSettings group,
            ControlsSettings settings, float2 target, bool dash)
        {
            // The same clamp the avatar itself uses, with the avatar's own radius: the avatar stops one
            // radius short of the camera's edge, so a cursor allowed all the way to it is a target the
            // avatar can never reach - it presses into its own clamp for as long as the cursor sits
            // there. This is the camera clamp, not collision: the cursor has no hitbox, it just may not
            // ask for a position the thing chasing it is not allowed to occupy.
            _cursorTarget = CollisionUtils.ClampCircleInRect(target, _cursorRadius, ClampRect);
            _hasCursor = true;
            _cursorKnown = true;
            _cursorOwner = device;

            return AvatarInput.FromTarget(_cursorTarget, dash);
        }

        private AvatarInput ResolveDirection(in ControlSample sample)
        {
            _hasCursor = false;
            _cursorOwner = null;

            return AvatarInput.FromDirection(sample.Direction, sample.DashPressed);
        }

        private void OnLeadChanged(ControlLeadChange change)
        {
            // A device that stops steering drops whatever gesture state it had: a held mouse button, a
            // stick origin, a drag. Otherwise switching back resumes a gesture the player has long
            // stopped making.
            if (change.Previous.HasValue && _drivers.TryGetValue(change.Previous.Value, out var previous))
                previous.Reset();

            _leadChanged.OnNext(change);
        }
    }
}