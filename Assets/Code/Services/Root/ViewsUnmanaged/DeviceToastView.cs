using System;
using BH.SDK.Models.Enums.Controls;
using BH.Services.Root.Services;
using SimpleUITK;
using UniRx;
using UnityEngine;
using UnityEngine.UIElements;
using VContainer.Unity;

namespace BH.Services.Root.ViewsUnmanaged
{
    // THE GAME SAYING IT NOTICED. A player who puts a mouse down and picks a pad up gets no
    // confirmation anywhere else that the switch landed - the focus ring only appears once they
    // actually move, and until then the screen is identical either way. This is the whole feedback:
    // the same picture Settings draws for that device, bottom left, for a moment.
    //
    // IT NEVER SPEAKS FIRST. `InterfaceDeviceTracker` withholds the first answer of a session, so
    // arriving with a keyboard and a mouse - the overwhelming case, and the one nothing needs to be
    // said about - draws nothing at all. Every later switch is a change and is shown.
    //
    // REAL SECONDS, NOT THE LEVEL CLOCK. This is interface feedback about a device, so it must last
    // the same time in a level running at double speed, in a paused one and on a menu with no level
    // at all - and `Time.unscaledDeltaTime` is what the checkpoint ramp's own speed modifier cannot
    // reach.
    //
    // Registered unmanaged, like the stats overlay and for the same three reasons: it belongs to no
    // navigation stack, nothing but its own timer shows or hides it, and a Back press must never
    // reach it.

    /// <summary>
    /// The bottom-left flash showing which control device the player just switched to.
    /// </summary>
    public class DeviceToastView : View, IInitializable, ITickable
    {
        private const string VisibleClass = "device-toast--visible";
        private const string IconStem = "controls-device-icon";

        // Long enough to be read out of the corner of an eye, short enough that it is gone before it
        // becomes something to wait out.
        private const float VisibleSeconds = 1.5f;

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

        // The same derivation `BaseControlsPanelView.ApplyIconClass` makes, restated rather than
        // shared because that one is `protected` on a base this view has no business deriving from -
        // it is a settings PANEL, with a settings group, a change stream and a disabled state, none
        // of which an indicator has.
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
