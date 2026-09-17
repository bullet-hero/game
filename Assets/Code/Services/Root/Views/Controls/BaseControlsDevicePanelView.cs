using BH.SDK.Models.Enums.Controls;
using BH.SDK.Models.Enums.Controls.Modes;
using BH.SDK.Models.SettingGroups.Controls;
using BH.Services.Shared;
using BH.Services.Shared.Controls;
using BH.Shared.Localization;
using UnityEngine.UIElements;

namespace BH.Services.Root.Views.Controls
{
    // One panel per device, and the mode is passed in rather than read: which fields make sense depends on
    // it (a dead zone means nothing to a delta, an on-screen stick exists only in Direction), and the panel
    // is re-bound whenever the row's mode dropdown changes. Keeping the mode as state here rather than
    // re-reading the settings every push is what lets ControlsDeviceView drive all six identically.

    /// <summary>
    /// Base of the six per-device panels inside the device block.
    /// </summary>
    public abstract class BaseControlsDevicePanelView : BaseControlsPanelView
    {
        private ControlMode _mode;

        protected ControlMode Mode => _mode;

        /// <summary> Which device this panel edits - what ControlsDeviceView shows it for. </summary>
        public abstract ControlDevice Device { get; }

        protected BaseControlsDevicePanelView(GameData gameData, ControlService controls, ILocalizedText text,
            VisualElement root)
            : base(gameData, controls, text, root) { }

        /// <summary> Re-reads the model for the given mode. Called every time the device is selected or
        /// its mode changes. </summary>
        public void Bind(ControlMode mode)
        {
            _mode = mode;
            Push();
        }

        protected BaseDeviceControlsSettings Group => Settings.GetDevice(Device);
    }
}
