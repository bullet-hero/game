using System.Threading;
using BH.Core.Services;
using BH.Core.Utils;
using BH.Services.GameEditor.Services;
using BH.Services.Shared.Localization;
using BH.Services.GameEditor.Utils;
using BH.Services.GameEditor.Views;
using BH.Services.Root.Services;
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
        private readonly ILocalizedText _loc;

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

        private readonly ABFolderService _afterBeatFolders;
        private readonly UserLogger _userLogger;
        private readonly InteropReportView _interopReport;
        private readonly Button _afterBeatExport;
        private readonly Label _afterBeatExportStatus;

        private readonly AsyncRunner<ClickEvent> _deleteLevelRunner;
        private readonly AsyncRunner<ClickEvent> _levelFormatRunner;
        private readonly AsyncRunner<ClickEvent> _metadataFormatRunner;

        private readonly CompositeDisposable _disposables;

        public LevelDangerousView(ViewManager manager, EditorService editor, GameData gameData,
            ABFolderService afterBeatFolders, UserLogger userLogger,
            InteropReportView interopReport, ScreenPanel panel, ILocalizedText loc, VisualElement root) : base(root)
        {
            _loc = loc;
            _afterBeatFolders = afterBeatFolders;
            _userLogger = userLogger;
            _interopReport = interopReport;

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
            _afterBeatExport = root.Q<Button>("afterbeat-export");
            _afterBeatExportStatus = root.Q<Label>("afterbeat-export-status");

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
            _confirmWindow.SubscribeBackdropClose(CloseConfirm).AddTo(_disposables);
            _levelFormatSave.SubscribeCallback<ClickEvent>(_levelFormatRunner.CallAsync).AddTo(_disposables);
            _metadataFormatSave.SubscribeCallback<ClickEvent>(_metadataFormatRunner.CallAsync).AddTo(_disposables);
            _afterBeatExport.SubscribeCallback<ClickEvent>(ExportToAfterBeat).AddTo(_disposables);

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

            _afterBeatExport.SetEnabled(_afterBeatFolders.IsSupported);
            _afterBeatExportStatus.text = _afterBeatFolders.IsSupported
                ? string.Empty
                : "Not available on this platform";
        }

        private const string ExportName = "Afterbeat export";

        // Writes the level out as an Afterbeat level folder. It belongs on this tab for the same
        // reason the format dropdowns do: it touches FILES rather than content, and it writes them
        // somewhere outside the game's own folders. What it CANNOT carry is not a footnote - the
        // console gets the one line that says how much, and the report window gets what.
        private void ExportToAfterBeat(ClickEvent evt)
        {
            if (!_gameData.ValidLevel) return;

            var folder = _afterBeatFolders.PickAndWrite(_gameData.Level, _gameData.MetaInfo.Meta, out var report);
            if (string.IsNullOrEmpty(folder))
            {
                _afterBeatExportStatus.text = _loc.Get("editor_afterbeat_export-cancelled");
                return;
            }

            _afterBeatExportStatus.text = folder;
            _userLogger.InfoKey("editor_afterbeat_exported", folder);

            if (report == null || report.IsClean)
            {
                _userLogger.InfoKey("editor_afterbeat_lossless");
                return;
            }

            _userLogger.Warn($"{InteropTextService.Summary(report, ExportName)} The song is not copied - " +
                             "put it in the exported folder by hand.");
            _interopReport.Open(report, ExportName);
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
        private void DeleteLevelCancel(ClickEvent evt) => CloseConfirm();

        private void CloseConfirm()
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