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
    // The control core's front door; ROOT-lifetime so the last-used device survives a screen swap. Sampling
    // is lazy and cached per frame (a Tick would lag LevelSimulated). Steers the AVATAR only; menu and editor
    // never ask it. CONTROLS_HISTORY.md section 15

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
        private bool _steeringBlocked;

        private float2 _cursorTarget;
        private float2 _avatarPosition;
        private float _cursorRadius;
        private bool _hasCursor;

        // Whether a cursor is DRAWN (_hasCursor) and where it was left (this) are separate: tilting while a
        // thumb drags drops the first, and only a session reset may clear this one. CONTROLS_HISTORY.md
        // section 15
        private bool _cursorKnown;
        private ControlDevice? _cursorOwner;

        // The previous GetInput's rect: carries a relative cursor into the new view so it stays
        // screen-anchored.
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

        // A per-frame answer ("an avatar asked for input recently"), never a stored flag - a flag outlives
        // its avatar. Recently, not this frame: Tick-drawn cursor and LevelSimulated steering are not
        // ordered.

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

            // Device.Application, NOT Application: only the Device.* wrappers follow the Device Simulator, so
            // every per-platform answer downstream follows the simulated device.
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

        // The live screen's UI root, set by RootChildService and cleared by its owner at teardown (never
        // stale).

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

        // A second finger while the first steers is a DASH, wherever it lands: swallow every OTHER finger's
        // whole gesture at the root (trickle-down). In-game only, and only while _steeredFrame (a paused
        // window takes taps).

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

        // A screen that owns a key owns it outright: the editor's Space is play/pause, so no Space dash
        // there.

        /// <summary> Marks keys as belonging to the current screen, so no driver reads them as input. </summary>
        public void ClaimKeys(KeyBindingMask keys) => _claimedKeys |= keys;

        /// <summary> Hands them back. Always paired with <see cref="ClaimKeys"/> by the screen that took
        /// them - this service outlives every screen. </summary>
        public void ReleaseKeys(KeyBindingMask keys) => _claimedKeys &= ~keys;

        // Moves steering, not removes the button: the hold button is the ONLY way Absolute mode steers.
        // Screen-scoped: never a settings write.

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

        // The stick's centre is not in a ControlSample (Direction has no cursor); only the driver knows it.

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
            _steeringBlocked = false;
            _hasCursor = false;
            _cursorKnown = false;
            _cursorOwner = null;
            _lastViewKnown = false;
            _damageGate.Reset();

            foreach (var driver in _drivers.Values)
                driver.Reset();
        }

        // Movement comes from the leader alone; a dash is honoured from EVERY eligible device, but never
        // takes the lead (ControlSample.HasInput).

        /// <summary>
        /// One frame of avatar control. Safe to call more than once per frame - the devices are sampled
        /// once and the answer is derived from that. <paramref name="cursorRadius"/> is the avatar's own
        /// collision radius, which the cursor is clamped by - see <see cref="ResolveCursor"/>.
        /// <paramref name="inDamage"/> is the avatar's knockback window - see <see cref="CursorDamageGate"/>.
        /// <paramref name="blocked"/>: the avatar takes no control - no input, no dash, no cursor.
        /// </summary>
        public AvatarInput GetInput(float2 avatarPosition, float cursorRadius = 0f, bool inDamage = false,
            bool blocked = false)
        {
            _steeringBlocked = blocked;
            var input = Steer(avatarPosition, cursorRadius, inDamage);
            if (blocked) return AvatarInput.None;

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

            // Sampled all the same, so the drivers see every press begin; the cursor is dropped, not moved.
            if (_steeringBlocked)
            {
                _hasCursor = false;
                _damageGate.Reset();
                return AvatarInput.None;
            }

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

            // A pointer resolves against the view; a stick or tilt against the play field (ClampRect), or an
            // editor panned away would park the cursor mid-view. Recorded every frame, so the carry spans one
            // frame.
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

        // ViewRect is the real camera (the editor pans it), ClampRect the LEVEL camera the avatar is bounded
        // by; they coincide in the game. CONTROLS_HISTORY.md section 15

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
                _holdButtonOverride, _steeringBlocked);

            foreach (var device in ControlDeviceCatalog.Devices)
            {
                if (!_drivers.TryGetValue(device, out var driver)) continue;
                if (!_resolver.IsEligible(settings, device, IsPresent)) continue;

                _samples[device] = driver.Sample(data);
            }
        }

        // Usage is reported from GetInput, not EnsureSampled: the settings readout and menu pointer must not
        // count.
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

        // Noise rejection, not a dead zone: one wobble must not take the lead from the device being held.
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

        // An idle frame is NOT the sample's own zero (that drags the avatar to the camera centre). What
        // letting go does is the pointer group's CursorReturn (mouse on, touch off). CONTROLS_HISTORY.md
        // section 15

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

            // Re-clamped, not replayed: the camera moves and the avatar radius animates, or the avatar and
            // its clamp fight.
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

        // The target is PINNED to the avatar while suppressed, so both ways out land under the player. The
        // dash is still forwarded: the cursor's state must not decide whether a press is read.
        // CONTROLS_HISTORY.md s.15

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
            // The avatar's own clamp and radius: it stops one radius short of the edge. Camera clamp, not
            // collision.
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