using BH.SDK.Models.Enums.Controls;
using BH.SDK.Models.Enums.Controls.Modes;
using BH.Services.Shared;
using BH.Services.Shared.Controls;
using BH.Services.Shared.Elements;
using BH.Services.Shared.UI;
using BH.Shared.Localization;
using BH.Shared.Extensions;
using UniRx;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.Root.Views.Controls
{
    /// <summary>
    /// The touchscreen: the finger offset, the dash gestures, and the on-screen layout Direction mode
    /// draws.
    /// </summary>
    public class ControlsTouchscreenView : BaseControlsDevicePanelView
    {
        private readonly Slider _offsetX;
        private readonly Slider _offsetY;
        private readonly Toggle _cursorReturn;
        private readonly Toggle _dashSecondFinger;
        private readonly Toggle _dashDoubleTap;
        private readonly Slider _doubleTapTime;
        private readonly Slider _tapTravel;
        private readonly DropdownField _handedness;

        private readonly VisualElement _directionGroup;
        private readonly DropdownField _joystickAnchor;
        private readonly Slider _joystickSize;
        private readonly Slider _joystickTravel;
        private readonly Toggle _joystickDynamic;
        private readonly DropdownField _dashAnchor;
        private readonly Slider _dashSize;

        // THE PHONE AND THE PAD ARE FACES, the model stays the fields'. The picker replaces the two
        // anchor dropdowns on screen (they stay in the tree, hidden, as the anchors' only other writer
        // - nothing is removed), and the pad sits above the two offset sliders it drives.
        private readonly ScreenAnchorPicker _anchorPicker;
        private readonly XYPad _offsetPad;
        private readonly SegmentedDropdown _handednessSegments;

        private const string LayoutJoystickKey = "settings_controls_touch-layout-joystick";
        private const string LayoutDashKey = "settings_controls_touch-layout-dash";

        private LocalizedEnumDropdown<Handedness> _handednessChoices;
        private LocalizedEnumDropdown<ScreenAnchor> _joystickAnchorChoices;
        private LocalizedEnumDropdown<ScreenAnchor> _dashAnchorChoices;

        public override ControlDevice Device => ControlDevice.Touchscreen;

        public ControlsTouchscreenView(GameData gameData, ControlService controls, ILocalizedText text,
            VisualElement root)
            : base(gameData, controls, text, root)
        {
            _offsetX = Root.Q<Slider>("controls-touch-finger-offset-x");
            _offsetY = Root.Q<Slider>("controls-touch-finger-offset-y");
            _cursorReturn = Root.Q<Toggle>("controls-touch-cursor-return");
            _dashSecondFinger = Root.Q<Toggle>("controls-touch-dash-second-finger");
            _dashDoubleTap = Root.Q<Toggle>("controls-touch-dash-double-tap");
            _doubleTapTime = Root.Q<Slider>("controls-touch-double-tap-time");
            _tapTravel = Root.Q<Slider>("controls-touch-tap-travel");
            _handedness = Root.Q<DropdownField>("controls-touch-handedness");

            _directionGroup = Root.Q<VisualElement>("controls-touch-direction-group");
            _joystickAnchor = Root.Q<DropdownField>("controls-touch-joystick-anchor");
            _joystickSize = Root.Q<Slider>("controls-touch-joystick-size");
            _joystickTravel = Root.Q<Slider>("controls-touch-joystick-travel");
            _joystickDynamic = Root.Q<Toggle>("controls-touch-joystick-dynamic");
            _dashAnchor = Root.Q<DropdownField>("controls-touch-dash-anchor");
            _dashSize = Root.Q<Slider>("controls-touch-dash-size");

            _anchorPicker = new ScreenAnchorPicker();
            _directionGroup.Insert(0, _anchorPicker);
            Display(_joystickAnchor, false);
            Display(_dashAnchor, false);

            _offsetPad = new XYPad { Min = new Vector2(-1f, -1f), Max = new Vector2(1f, 1f) };
            _offsetX.parent.Insert(_offsetX.parent.IndexOf(_offsetX), _offsetPad);

            _handednessSegments = new SegmentedDropdown(_handedness);
        }

        protected override void RegisterOwn()
        {
            _handednessChoices = LocalizedDropdown<Handedness>(_handedness,
                value => Settings.Touchscreen.Handedness = value);
            _joystickAnchorChoices = LocalizedDropdown<ScreenAnchor>(_joystickAnchor,
                value => Settings.Touchscreen.JoystickAnchor = value);
            _dashAnchorChoices = LocalizedDropdown<ScreenAnchor>(_dashAnchor,
                value => Settings.Touchscreen.DashButtonAnchor = value);

            _offsetX.SubscribeCallbackValue(_ => Write(() =>
                Settings.Touchscreen.FingerOffsetX = _offsetX.value)).AddTo(Disposables);
            _offsetY.SubscribeCallbackValue(_ => Write(() =>
                Settings.Touchscreen.FingerOffsetY = _offsetY.value)).AddTo(Disposables);
            _cursorReturn.SubscribeCallbackValue(_ => Write(() =>
                Settings.Touchscreen.CursorReturn = _cursorReturn.value)).AddTo(Disposables);
            _dashSecondFinger.SubscribeCallbackValue(_ => Write(() =>
                Settings.Touchscreen.DashOnSecondFinger = _dashSecondFinger.value)).AddTo(Disposables);
            _dashDoubleTap.SubscribeCallbackValue(_ => Write(() =>
                Settings.Touchscreen.DashOnDoubleTap = _dashDoubleTap.value)).AddTo(Disposables);
            _doubleTapTime.SubscribeCallbackValue(_ => Write(() =>
                Settings.Touchscreen.DoubleTapTime = _doubleTapTime.value)).AddTo(Disposables);
            _tapTravel.SubscribeCallbackValue(_ => Write(() =>
                Settings.Touchscreen.TapMaxTravel = _tapTravel.value)).AddTo(Disposables);

            _joystickSize.SubscribeCallbackValue(_ => Write(() =>
                Settings.Touchscreen.JoystickSize = _joystickSize.value)).AddTo(Disposables);
            _joystickTravel.SubscribeCallbackValue(_ => Write(() =>
                Settings.Touchscreen.JoystickTravel = _joystickTravel.value)).AddTo(Disposables);
            _joystickDynamic.SubscribeCallbackValue(_ => Write(() =>
                Settings.Touchscreen.JoystickDynamicOrigin = _joystickDynamic.value)).AddTo(Disposables);
            _dashSize.SubscribeCallbackValue(_ => Write(() =>
                Settings.Touchscreen.DashButtonSize = _dashSize.value)).AddTo(Disposables);

            _anchorPicker.Picked.Subscribe(pick => Write(() =>
            {
                if (pick.target == ScreenAnchorTarget.Joystick) Settings.Touchscreen.JoystickAnchor = pick.anchor;
                else Settings.Touchscreen.DashButtonAnchor = pick.anchor;
            })).AddTo(Disposables);

            // Every write above lands in the model before these run - the pickers re-read it rather
            // than trusting their own last pick, so a mirrored hand or a push is always what they show.
            OnAnyChanged.Subscribe(_ => PushFaces()).AddTo(Disposables);

            _offsetPad.Changed.Subscribe(point =>
            {
                _offsetX.value = point.x;
                _offsetY.value = point.y;
            }).AddTo(Disposables);

            _handednessSegments.AddTo(Disposables);
        }

        protected override void PushOwn()
        {
            var settings = Settings.Touchscreen;

            _offsetX.SetValueWithoutNotify(settings.FingerOffsetX);
            _offsetY.SetValueWithoutNotify(settings.FingerOffsetY);
            _cursorReturn.SetValueWithoutNotify(settings.CursorReturn);
            _dashSecondFinger.SetValueWithoutNotify(settings.DashOnSecondFinger);
            _dashDoubleTap.SetValueWithoutNotify(settings.DashOnDoubleTap);
            _doubleTapTime.SetValueWithoutNotify(settings.DoubleTapTime);
            _tapTravel.SetValueWithoutNotify(settings.TapMaxTravel);
            _handednessChoices.SetValueWithoutNotify(settings.Handedness);

            _joystickAnchorChoices.SetValueWithoutNotify(settings.JoystickAnchor);
            _joystickSize.SetValueWithoutNotify(settings.JoystickSize);
            _joystickTravel.SetValueWithoutNotify(settings.JoystickTravel);
            _joystickDynamic.SetValueWithoutNotify(settings.JoystickDynamicOrigin);
            _dashAnchorChoices.SetValueWithoutNotify(settings.DashButtonAnchor);
            _dashSize.SetValueWithoutNotify(settings.DashButtonSize);

            // The offset keeps the thumb off the avatar, which only matters when the finger IS the cursor;
            // the on-screen layout only exists where there is one to draw.
            // A cursor-mode question: Direction mode has no cursor to return.
            Display(_cursorReturn, Mode != ControlMode.Direction);
            Display(_offsetX, Mode == ControlMode.Absolute);
            Display(_offsetY, Mode == ControlMode.Absolute);
            Display(_offsetPad, Mode == ControlMode.Absolute);
            Display(_directionGroup, Mode == ControlMode.Direction);

            _anchorPicker.SetCaptions(Text.Get(LayoutJoystickKey), Text.Get(LayoutDashKey));
            PushFaces();
        }

        private void PushFaces()
        {
            var settings = Settings.Touchscreen;
            _anchorPicker.SetLayout(settings.JoystickAnchor, settings.DashButtonAnchor, settings.Handedness);
            _offsetPad.SetValueWithoutNotify(new Vector2(settings.FingerOffsetX, settings.FingerOffsetY));
            _handednessSegments.Refresh();
        }
    }
}
