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
    // THE GAME SAYING IT NOTICED. A player who puts a mouse down and picks a pad up gets no
    // confirmation anywhere else that the switch landed - the focus ring only appears once they
    // actually move, and until then the screen is identical either way. This is the whole feedback:
    // the same picture Settings draws for that device, bottom right, for a second.
    //
    // THE MAIN MENU AND NOWHERE ELSE, which is why it lives in this assembly rather than in the
    // panel root beside the stats overlay. It is an orientation aid for a session that has just
    // started - the screen a player is on while they decide what to pick things up with - and drawn
    // over a running level or the editor it would be a notification about something the player is
    // not currently thinking about. It is inside `StartMenuScreen.uxml`, so it goes away with that
    // screen for free: no visibility rule and nothing to keep in step.
    //
    // IT NEVER SPEAKS FIRST. `InterfaceDeviceTracker` withholds the first answer of a session, so
    // arriving with a keyboard and a mouse - the overwhelming case, and the one nothing needs to be
    // said about - draws nothing at all. Every later switch is a change and is shown.
    //
    // REAL SECONDS, NOT THE LEVEL CLOCK. This is interface feedback about a device, so it must last
    // the same time whatever the menu's background arena is doing - and `Time.unscaledDeltaTime` is
    // what a playback speed cannot reach.
    //
    // Registered unmanaged, like the stats overlay and for the same three reasons: it belongs to no
    // navigation stack, nothing but its own timer shows or hides it, and a Back press must never
    // reach it.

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
