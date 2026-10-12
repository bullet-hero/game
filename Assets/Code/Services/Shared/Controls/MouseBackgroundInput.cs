using UnityEngine.InputSystem;
#if UNITY_STANDALONE && !UNITY_EDITOR
using BH.Shared.Logging;
using UnityEngine;
#endif

namespace BH.Services.Shared.Controls
{
    // Not a layout override on Mouse: it rebuilds FastMouse as a plain Mouse keeping the event-merger flag, and
    // the player throws on mouse events. Not IgnoreFocus: pads would stay live too. Why and what to check by
    // hand: Docs/Architecture/CONTROLS.md, "Input without focus".

    /// <summary> Keeps the mouse running while the window has no focus, so the wheel and hover reach the
    /// window under the cursor as in any desktop app. Installed in desktop players only. </summary>
    public static class MouseBackgroundInput
    {
        /// <summary> Whether a device change is the Input System disabling a mouse because the app lost
        /// focus, which this undoes. </summary>
        public static bool ShouldReenable(bool isMouse, InputDeviceChange change, bool focused)
            => isMouse && change == InputDeviceChange.Disabled && !focused;

#if UNITY_STANDALONE && !UNITY_EDITOR
        private static bool _logged;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install() => InputSystem.onDeviceChange += OnDeviceChange;

        private static void OnDeviceChange(InputDevice device, InputDeviceChange change)
        {
            if (!ShouldReenable(device is Mouse, change, Application.isFocused)) return;

            InputSystem.EnableDevice(device);
            if (_logged) return;

            _logged = true;
            BHLogger.Log($"[MouseBackgroundInput] '{device.layout}' kept running without focus: {device.enabled}");
        }
#endif
    }
}