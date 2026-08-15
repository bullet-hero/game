using System.Threading;
using BH.Core.Services;
using BH.Core.Utils;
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
    // Level deletion plus the level's own on-disk file format. The format rows live here rather than
    // beside the level's authored settings because rewriting a level in another format deletes the
    // file the old one left behind (FileLoaderService.SaveEnvelope) - it touches the files, not the
    // content. Nothing is reloaded by it: see EditorService.SaveLevelAs.
    public class LevelDangerousView : View
    {
        private readonly Button _deleteLevelOpen;

        private readonly ViewManager _manager;
        private readonly EditorService _editor;
        private readonly GameData _gameData;
        private readonly VisualElement _confirmWindow;
        private readonly Button _deleteLevelConfirm;
        private readonly Button _deleteLevelCancel;

        private readonly DropdownField _levelFormat;
        private readonly DropdownField _metadataFormat;
        private readonly Button _levelFormatSave;
        private readonly Button _metadataFormatSave;

        private readonly AsyncRunner<ClickEvent> _deleteLevelRunner;
        private readonly AsyncRunner<ClickEvent> _levelFormatRunner;
        private readonly AsyncRunner<ClickEvent> _metadataFormatRunner;

        private readonly CompositeDisposable _disposables;

        public LevelDangerousView(ViewManager manager, EditorService editor, GameData gameData,
            ScreenPanel panel, VisualElement root) : base(root)
        {
            _deleteLevelOpen = root.Q<Button>("delete-level-open");

            _manager = manager;
            _editor = editor;
            _gameData = gameData;
            _confirmWindow = panel.Root.Q<VisualElement>("delete-level-window");
            _deleteLevelConfirm = _confirmWindow.Q<Button>("delete-level-confirm");
            _deleteLevelCancel = _confirmWindow.Q<Button>("delete-level-cancel");

            _levelFormat = root.Q<DropdownField>("level-format");
            _metadataFormat = root.Q<DropdownField>("metadata-format");
            _levelFormatSave = root.Q<Button>("level-format-save");
            _metadataFormatSave = root.Q<Button>("metadata-format-save");

            _deleteLevelRunner = new AsyncRunner<ClickEvent>(DeleteLevel);
            _levelFormatRunner = new AsyncRunner<ClickEvent>(SaveLevelFormat);
            _metadataFormatRunner = new AsyncRunner<ClickEvent>(SaveMetadataFormat);
            _confirmWindow.style.display = new StyleEnum<DisplayStyle>(DisplayStyle.None);
            _disposables = new CompositeDisposable(8);
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            _deleteLevelOpen.SubscribeCallback<ClickEvent>(DeleteLevelOpen).AddTo(_disposables);
            _deleteLevelConfirm.SubscribeCallback<ClickEvent>(_deleteLevelRunner.CallAsync).AddTo(_disposables);
            _deleteLevelCancel.SubscribeCallback<ClickEvent>(DeleteLevelCancel).AddTo(_disposables);
            _levelFormatSave.SubscribeCallback<ClickEvent>(_levelFormatRunner.CallAsync).AddTo(_disposables);
            _metadataFormatSave.SubscribeCallback<ClickEvent>(_metadataFormatRunner.CallAsync).AddTo(_disposables);

            _deleteLevelRunner.AddTo(_disposables);
            _levelFormatRunner.AddTo(_disposables);
            _metadataFormatRunner.AddTo(_disposables);
        }

        // Both dropdowns show what the files on disk ACTUALLY are, so they are pushed on every show:
        // creating, loading or converting a level all move MetaInfo behind this screen's back, and a
        // stale dropdown here would offer to "convert" a level to the format it is already in.
        protected override void ShowImpl()
        {
            base.ShowImpl();
            RefreshFormats();
        }

        private void RefreshFormats()
        {
            _levelFormat.index = SerializationModeUtils.ToIndex(_gameData.MetaInfo.LevelFormat);
            _metadataFormat.index = SerializationModeUtils.ToIndex(_gameData.MetaInfo.MetaFormat);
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
        private async UniTask SaveLevelFormat(ClickEvent evt, CancellationToken token)
        {
            await _editor.SaveLevelAs(SerializationModeUtils.FromIndex(_levelFormat.index), token);
            RefreshFormats();
        }
        private async UniTask SaveMetadataFormat(ClickEvent evt, CancellationToken token)
        {
            await _editor.SaveMetaAs(SerializationModeUtils.FromIndex(_metadataFormat.index), token);
            RefreshFormats();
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