using BH.SDK.Models.Enums.Controls;
using BH.Services.Shared;
using BH.Services.Shared.Controls;
using BH.Shared.Extensions;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Services.Root.Views.Controls
{
    /// <summary>
    /// Settings above any single device: how the leading one is chosen, and how the shared cursor looks.
    /// </summary>
    public class ControlsCommonView : BaseControlsPanelView
    {
        private readonly DropdownField _selection;
        private readonly DropdownField _manualDevice;
        private readonly Toggle _cursorVisible;
        private readonly Slider _cursorScale;
        private readonly Toggle _cursorRecenter;
        private readonly Toggle _cursorReturn;

        public ControlsCommonView(GameData gameData, ControlService controls, VisualElement root)
            : base(gameData, controls, root)
        {
            _selection = Root.Q<DropdownField>("controls-selection");
            _manualDevice = Root.Q<DropdownField>("controls-manual-device");
            _cursorVisible = Root.Q<Toggle>("controls-cursor-visible");
            _cursorScale = Root.Q<Slider>("controls-cursor-scale");
            _cursorRecenter = Root.Q<Toggle>("controls-cursor-recenter");
            _cursorReturn = Root.Q<Toggle>("controls-cursor-return");
        }

        protected override void RegisterImpl()
        {
            FillEnumChoices<DeviceSelection>(_selection);
            FillEnumChoices<ControlDevice>(_manualDevice);

            _selection.SubscribeCallbackValue(_ => Write(() =>
            {
                Settings.Common.Selection = ParseEnum(_selection.value, DeviceSelection.Auto);
                RefreshManualDevice();
            })).AddTo(Disposables);

            _manualDevice.SubscribeCallbackValue(_ => Write(() =>
                Settings.Common.ManualDevice = ParseEnum(_manualDevice.value, ControlDevice.KeyboardMouse)))
                .AddTo(Disposables);

            _cursorVisible.SubscribeCallbackValue(_ => Write(() =>
                Settings.Common.CursorVisible = _cursorVisible.value)).AddTo(Disposables);
            _cursorScale.SubscribeCallbackValue(_ => Write(() =>
                Settings.Common.CursorScale = _cursorScale.value)).AddTo(Disposables);
            _cursorRecenter.SubscribeCallbackValue(_ => Write(() =>
                Settings.Common.CursorRecenter = _cursorRecenter.value)).AddTo(Disposables);
            _cursorReturn.SubscribeCallbackValue(_ => Write(() =>
                Settings.Common.CursorReturn = _cursorReturn.value)).AddTo(Disposables);
        }

        protected override void PushImpl()
        {
            _selection.value = Settings.Common.Selection.ToString();
            _manualDevice.value = Settings.Common.ManualDevice.ToString();
            _cursorVisible.SetValueWithoutNotify(Settings.Common.CursorVisible);
            _cursorScale.SetValueWithoutNotify(Settings.Common.CursorScale);
            _cursorRecenter.SetValueWithoutNotify(Settings.Common.CursorRecenter);
            _cursorReturn.SetValueWithoutNotify(Settings.Common.CursorReturn);

            RefreshManualDevice();
        }

        // The pinned device is only read under Manual, so under Auto the row is disabled rather than
        // hidden: a hidden control is one a player looks for and concludes is missing.
        private void RefreshManualDevice()
            => _manualDevice.SetEnabled(Settings.Common.Selection == DeviceSelection.Manual);
    }
}
