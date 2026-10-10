using BH.Core.Utils;
using BH.SDK.Models.Enums.Controls;
using BH.SDK.Models.Enums.Controls.Modes;
using BH.SDK.Models.SettingGroups;
using BH.Services.Shared;
using SimpleUITK;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.UIElements;
using VContainer.Unity;

namespace BH.Services.Shared.Controls
{
    // Draws what OnScreenLayout and the touch driver report - one computation used twice - and owns no input.
    // Every element stays picking-mode="Ignore" (a pointer-accepting element swallows the touch it draws).
    // Shown only when the leader needs it. CONTROLS_HISTORY.md section 15

    /// <summary>
    /// Draws the on-screen touch controls: the movement stick and the dash button.
    /// </summary>
    public class OnScreenControlsView : View, ITickable
    {
        private readonly GameData _gameData;
        private readonly ControlService _controls;

        private readonly VisualElement _joystick;
        private readonly VisualElement _joystickKnob;
        private readonly VisualElement _dash;

        /// <summary>How far the knob travels inside its own base, as a fraction of the base's size.</summary>
        private const float KnobTravel = 0.28f;

        public OnScreenControlsView(GameData gameData, ControlService controls, VisualElement root)
            : base(root)
        {
            _gameData = gameData;
            _controls = controls;

            _joystick = Root.Q<VisualElement>("onscreen-joystick");
            _joystickKnob = Root.Q<VisualElement>("onscreen-joystick-knob");
            _dash = Root.Q<VisualElement>("onscreen-dash");
        }

        public void Tick()
        {
            var settings = _gameData.Settings?.Controls;
            if (settings == null)
            {
                Display(_joystick, false);
                Display(_dash, false);
                return;
            }

            var device = _controls.ActiveDevice();
            var aspect = CameraMath.GetRealAspect();

            var showJoystick = device == ControlDevice.Touchscreen
                               && settings.Touchscreen.Mode == TouchscreenControlMode.Direction;

            var showDash = showJoystick
                           || (device == ControlDevice.DeviceGyro
                               && settings.DeviceGyro.DashSource == GyroDashSource.ScreenButton);

            Display(_joystick, showJoystick);
            Display(_dash, showDash);

            if (showJoystick) LayoutJoystick(settings, aspect);
            if (showDash) LayoutDash(settings, device, aspect);
        }

        private void LayoutJoystick(ControlsSettings settings, float aspect)
        {
            var touch = settings.Touchscreen;
            var rect = OnScreenLayout.GetRect(touch.JoystickAnchor, touch.JoystickSize, touch.Handedness, aspect);

            // Drawn at the driver's measured origin ("Joystick Follows Finger"), not at the anchor.
            if (_controls.TryGetTouchStickOrigin(out var origin))
                rect = OnScreenLayout.CenterOn(rect, origin);

            Place(_joystick, rect);

            // The knob shows the direction the driver actually resolved, dead zone and inversion included -
            // a second reading of the raw touch here would drift from what the avatar is doing.
            var direction = float2.zero;
            if (_controls.TryGetSample(ControlDevice.Touchscreen, out var sample) && sample.Valid)
                direction = sample.Direction;

            var offset = direction * KnobTravel * 100f;
            _joystickKnob.style.translate = new Translate(Length.Percent(offset.x), Length.Percent(-offset.y));
        }

        private void LayoutDash(ControlsSettings settings,
            ControlDevice? device, float aspect)
        {
            var anchor = ScreenAnchor.BottomRight;
            var size = 0.18f;
            var handedness = settings.Touchscreen.Handedness;

            if (device == ControlDevice.DeviceGyro)
            {
                anchor = settings.DeviceGyro.DashButtonAnchor;
                size = settings.DeviceGyro.DashButtonSize;

                // The gyro's own button is not part of the touch layout, so it is not mirrored with it:
                // Handedness describes where the stick and its dash button sit relative to each other.
                handedness = Handedness.Right;
            }
            else
            {
                anchor = settings.Touchscreen.DashButtonAnchor;
                size = settings.Touchscreen.DashButtonSize;
            }

            Place(_dash, OnScreenLayout.GetRect(anchor, size, handedness, aspect));
        }

        // Screen fractions are measured from the bottom, UI Toolkit's own from the top.
        private static void Place(VisualElement element, Rect rect)
        {
            element.style.left = Length.Percent(rect.xMin * 100f);
            element.style.top = Length.Percent((1f - rect.yMax) * 100f);
            element.style.width = Length.Percent(rect.width * 100f);
            element.style.height = Length.Percent(rect.height * 100f);
        }

        private static void Display(VisualElement element, bool visible)
            => element.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
    }
}
