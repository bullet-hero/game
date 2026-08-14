using System.Threading;
using BH.Core.Services;
using BH.Services.GameEditor.Services;
using BH.Services.GameEditor.Views;
using BH.Services.Root.Utils;
using BH.Services.Shared;
using BH.Shared.Async;
using BH.Shared.Extensions;
using BH.Shared.Logging;
using Cysharp.Threading.Tasks;
using SimpleUITK;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.ViewsUnmanaged
{
    public class LevelDangerousView : View
    {
        private readonly Button _deleteLevelOpen;
        
        private readonly ViewManager _manager;
        private readonly EditorService _editor;
        private readonly VisualElement _confirmWindow;
        private readonly Button _deleteLevelConfirm;
        private readonly Button _deleteLevelCancel;

        private readonly AsyncRunner<ClickEvent> _deleteLevelRunner;
        
        private readonly CompositeDisposable _disposables;

        public LevelDangerousView(ViewManager manager, EditorService editor,
            ScreenPanel panel, VisualElement root) : base(root)
        {
            _deleteLevelOpen = root.Q<Button>("delete-level-open");

            _manager = manager;
            _editor = editor;
            _confirmWindow = panel.Root.Q<VisualElement>("delete-level-window");
            _deleteLevelConfirm = _confirmWindow.Q<Button>("delete-level-confirm");
            _deleteLevelCancel = _confirmWindow.Q<Button>("delete-level-cancel");

            _deleteLevelRunner = new AsyncRunner<ClickEvent>(DeleteLevel);
            _confirmWindow.style.display = new StyleEnum<DisplayStyle>(DisplayStyle.None);
            _disposables = new CompositeDisposable(4);
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            _deleteLevelOpen.SubscribeCallback<ClickEvent>(DeleteLevelOpen).AddTo(_disposables);
            _deleteLevelConfirm.SubscribeCallback<ClickEvent>(_deleteLevelRunner.CallAsync).AddTo(_disposables);
            _deleteLevelCancel.SubscribeCallback<ClickEvent>(DeleteLevelCancel).AddTo(_disposables);

            _deleteLevelRunner.AddTo(_disposables);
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
        private async UniTask DeleteLevel(ClickEvent evt, CancellationToken token)
        {
            await _editor.Delete();
            _confirmWindow.style.display = new StyleEnum<DisplayStyle>(DisplayStyle.None);
            _manager.Hide<LevelSettingsView>();
            _manager.Show<EditorSettingsView>();
            BHLogger.Log("Delete Level");
        }
    }
}