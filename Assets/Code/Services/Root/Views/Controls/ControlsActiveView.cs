using BH.Services.Shared;
using BH.Services.Shared.Controls;
using BH.Shared.Localization;
using UnityEngine.UIElements;

namespace BH.Services.Root.Views.Controls
{
    // The output of the rules, next to their input. Everything else on this tab is what a player SETS -
    // the gates, a priority order, a mode per device - and none of it says which device is steering right
    // now. Without this row the only way to find out is to move the avatar and watch.
    //
    // Refreshed by asking rather than by subscribing, because resolving is what produces the answer: with
    // no level loaded nothing else resolves, so a lead-change subscription alone would leave this reading
    // "-" until gameplay started.

    /// <summary>
    /// The read-only "Active now" row: which device drives the avatar, in which mode.
    /// </summary>
    public class ControlsActiveView : BaseControlsPanelView
    {
        private readonly Label _device;
        private readonly VisualElement _icon;

        public ControlsActiveView(GameData gameData, ControlService controls, ILocalizedText text,
            VisualElement root)
            : base(gameData, controls, text, root)
        {
            _device = Root.Q<Label>("controls-active-device");
            _icon = Root.Q<VisualElement>("controls-active-icon");
        }

        protected override void RegisterImpl() { }

        protected override void PushImpl() => Refresh();

        /// <summary> Driven by SettingsView's own Tick while the screen is open. </summary>
        public void Tick() => Refresh();

        private void Refresh()
        {
            _device.text = Describe();

            // Nothing is steering yet - an icon of the last device that did would be a claim the row
            // itself is refusing to make with its "-".
            var device = Controls.ActiveDevice();
            if (_icon == null) return;

            _icon.style.display = device.HasValue ? DisplayStyle.Flex : DisplayStyle.None;
            if (device.HasValue) ApplyIconClass(_icon, "controls-device-icon", device.Value);
        }

        private string Describe()
        {
            var device = Controls.ActiveDevice();
            if (!device.HasValue) return "-"; // a dash, not a word: nothing is steering yet

            var mode = Settings.GetDevice(device.Value).GeneralMode;
            return Localized(device.Value) + " (" + Localized(mode) + ")";
        }
    }
}
