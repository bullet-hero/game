using BH.Services.Shared;
using BH.Services.Shared.Controls;
using BH.Shared.Localization;
using BH.Shared.Extensions;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Services.Root.Views.Controls
{
    /// <summary>
    /// Settings above any single device: how the shared cursor looks and behaves. Which device leads
    /// is not a setting - it is the one used last.
    /// </summary>
    public class ControlsCommonView : BaseControlsPanelView
    {
        private readonly Toggle _cursorVisible;
        private readonly Slider _cursorScale;
        private readonly Toggle _cursorRecenter;

        public ControlsCommonView(GameData gameData, ControlService controls, ILocalizedText text,
            VisualElement root)
            : base(gameData, controls, text, root)
        {
            _cursorVisible = Root.Q<Toggle>("controls-cursor-visible");
            _cursorScale = Root.Q<Slider>("controls-cursor-scale");
            _cursorRecenter = Root.Q<Toggle>("controls-cursor-recenter");
        }

        protected override void RegisterImpl()
        {
            _cursorVisible.SubscribeCallbackValue(_ => Write(() =>
                Settings.Common.CursorVisible = _cursorVisible.value)).AddTo(Disposables);
            _cursorScale.SubscribeCallbackValue(_ => Write(() =>
                Settings.Common.CursorScale = _cursorScale.value)).AddTo(Disposables);
            _cursorRecenter.SubscribeCallbackValue(_ => Write(() =>
                Settings.Common.CursorRecenter = _cursorRecenter.value)).AddTo(Disposables);
        }

        protected override void PushImpl()
        {
            _cursorVisible.SetValueWithoutNotify(Settings.Common.CursorVisible);
            _cursorScale.SetValueWithoutNotify(Settings.Common.CursorScale);
            _cursorRecenter.SetValueWithoutNotify(Settings.Common.CursorRecenter);
        }
    }
}