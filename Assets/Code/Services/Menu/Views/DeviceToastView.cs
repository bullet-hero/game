using System;
using BH.SDK.Models.Enums.Controls;
using BH.Services.Root.Services;
using SimpleUITK;
using UniRx;
using UnityEngine;
using UnityEngine.UIElements;
using VContainer.Unity;

namespace BH.Services.Menu.Views
{
    // Confirms an input-device switch (the picture Settings draws for it, bottom right, for a second).
    // Main menu only, so it lives in StartMenuScreen.uxml; never speaks first; timed in real seconds.
    // Registered unmanaged: no navigation stack, only its own timer shows it (Services/Menu/CLAUDE.md).

    /// <summary>
    /// The bottom-right flash on the main menu showing which control device the player just
    /// switched to.
    /// </summary>
    public class DeviceToastView : View, IInitializable, ITickable
    {
        private const string VisibleClass = "device-toast--visible";
        private const string IconStem = "controls-device-icon";

        // Long enough to be read out of the corner of an eye, short enough that it is gone before it
        // becomes something to wait out. The fade out is the stylesheet's, so what actually
        // disappears is the opacity rather than the element.
        private const float VisibleSeconds = 1f;

        private readonly InterfaceDeviceService _devices;
        private readonly VisualElement _icon;

        private IDisposable _subscription;
        private float _remaining;

        public DeviceToastView(InterfaceDeviceService devices, VisualElement root) : base(root)
        {
            _devices = devices;
            _icon = Root.Q<VisualElement>("device-toast-icon");
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();

            _subscription = _devices.Changed.Subscribe(Show);
        }

        protected override void DisposeImpl()
        {
            base.DisposeImpl();

            _subscription?.Dispose();
        }

        public void Tick()
        {
            if (_remaining <= 0f) return;

            _remaining -= Time.unscaledDeltaTime;
            if (_remaining > 0f) return;

            Root.RemoveFromClassList(VisibleClass);
        }

        // A second switch while the first is still up restarts the clock rather than queueing:
        // whatever the player is holding NOW is the only true answer, and two pictures in a row is
        // noise about a decision they already made.
        private void Show(ControlDevice device)
        {
            ApplyIcon(device);

            Root.AddToClassList(VisibleClass);
            _remaining = VisibleSeconds;
        }

        // The same derivation as BaseControlsPanelView.ApplyIconClass, restated: that one is protected on a
        // settings-panel base this indicator has no business deriving from.
        private void ApplyIcon(ControlDevice device)
        {
            if (_icon == null) return;

            foreach (ControlDevice member in Enum.GetValues(typeof(ControlDevice)))
                _icon.RemoveFromClassList(IconStem + "--" + Kebab(member.ToString()));

            _icon.AddToClassList(IconStem + "--" + Kebab(device.ToString()));
        }

        private static string Kebab(string value)
        {
            var builder = new System.Text.StringBuilder(value.Length + 4);
            builder.Append(char.ToLowerInvariant(value[0]));

            for (var i = 1; i < value.Length; i++)
            {
                if (char.IsUpper(value[i]) && !char.IsUpper(value[i - 1])) builder.Append('-');
                builder.Append(char.ToLowerInvariant(value[i]));
            }

            return builder.ToString();
        }
    }
}
