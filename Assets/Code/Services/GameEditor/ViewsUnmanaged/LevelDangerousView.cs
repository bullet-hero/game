using BH.Shared.Extensions;
using BH.Shared.Logging;
using SimpleUITK;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.ViewsUnmanaged
{
    public class LevelDangerousView : View
    {
        private readonly Button _deleteLevelOpen;
        
        private readonly VisualElement _confirmWindow;
        private readonly Button _deleteLevelConfirm;
        private readonly Button _deleteLevelCancel;

        private readonly CompositeDisposable _disposables;

        public LevelDangerousView(VisualElement confirmWindow, VisualElement root) : base(root)
        {
            _deleteLevelOpen = root.Q<Button>("delete-level-open");
            
            _confirmWindow = confirmWindow;
            _deleteLevelConfirm = confirmWindow.Q<Button>("delete-level-confirm");
            _deleteLevelCancel = confirmWindow.Q<Button>("delete-level-cancel");

            _confirmWindow.style.display = new StyleEnum<DisplayStyle>(DisplayStyle.None);
            _disposables = new CompositeDisposable(4);
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            _deleteLevelOpen.SubscribeCallback<ClickEvent>(DeleteLevelOpen).AddTo(_disposables);
            _deleteLevelConfirm.SubscribeCallback<ClickEvent>(DeleteLevelConfirm).AddTo(_disposables);
            _deleteLevelCancel.SubscribeCallback<ClickEvent>(DeleteLevelCancel).AddTo(_disposables);
        }
        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _disposables.Dispose();
        }

        private void DeleteLevelOpen(ClickEvent evt)
        {
            _confirmWindow.style.display = new StyleEnum<DisplayStyle>(DisplayStyle.Flex);
        }
        private void DeleteLevelCancel(ClickEvent evt)
        {
            _confirmWindow.style.display = new StyleEnum<DisplayStyle>(DisplayStyle.None);
        }
        private void DeleteLevelConfirm(ClickEvent evt)
        {
            // BHLogger.Log("TODO Delete Level");
        }
    }
}