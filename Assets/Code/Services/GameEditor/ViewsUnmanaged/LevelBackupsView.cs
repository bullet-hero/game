using BH.Services.Shared.Storage;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using BH.Core.Services;
using BH.Core.Utils;
using BH.Services.GameEditor.Services;
using BH.Services.GameEditor.Views;
using BH.Services.Root.Utils;
using BH.Services.Shared;
using BH.Services.Shared.Progress;
using BH.Services.Shared.UI;
using BH.Shared.Async;
using BH.Shared.Extensions;
using BH.Shared.Localization;
using Cysharp.Threading.Tasks;
using SimpleUITK;
using UniRx;
using UnityEngine.UIElements;
using BH.Services.Shared.ViewsUnmanaged;

namespace BH.Services.GameEditor.ViewsUnmanaged
{
    // THE LIST READS NOTHING BUT FILE NAMES, and that is the feature rather than an optimization: a
    // level is seconds of deserialization, an author looking for the right copy opens this with a
    // dozen of them in the folder, and a preview would mean paying for every one of them to answer a
    // question the timestamp in the name already answers. `LevelBackupService` hands over
    // `FileInfo`s, sorted newest first by that same name.
    //
    // TWO MODALS, ONE VIEW, because they are one decision taken in two steps: this list is a
    // browser and picking a row commits nothing. The confirmation is a SIBLING element declared
    // after this one in `LevelSettingsScreen.uxml` - sibling order is draw order, so a confirmation
    // declared inside or before the browser would open underneath it. The shared
    // `DangerousActionView` cannot serve here for the same reason one level up: it lives in
    // `EditorScreen.uxml`, which this whole screen covers.
    //
    // What restoring actually does is `EditorService.RestoreBackupAsync` - a file copy plus an
    // ordinary reload, under one busy slot. This view owns the question, never the answer.

    /// <summary> The Level Settings backups browser: every automatic copy of the open level, and the
    /// confirmation in front of restoring one. </summary>
    public class LevelBackupsView : View
    {
        private readonly ViewManager _manager;
        private readonly EditorService _editor;
        private readonly UnsavedChangesGuard _unsavedChanges;
        private readonly GameData _gameData;
        private readonly FileSystemService _fileSystem;
        private readonly ILocalizedText _loc;

        private readonly ListView _list;
        private readonly Label _empty;
        private readonly Button _openFolder;
        private readonly Button _refresh;
        private readonly Button _cancel;
        private readonly Button _close;

        private readonly VisualElement _confirmWindow;
        private readonly Label _confirmMessage;
        private readonly Button _confirm;
        private readonly Button _confirmCancel;
        private readonly Button _confirmClose;

        private readonly BusyButtonView _confirmBusy;
        private readonly AsyncRunner<ClickEvent> _restoreRunner;

        // Rebuilt on every refresh rather than aliased: the folder is written by the autosave timer
        // while this is open, so the only honest snapshot is the one taken when the author asked.
        private readonly List<FileInfo> _backups = new();

        private FileInfo _pending;

        private readonly KeybindingsService _keybindings;
        private IDisposable _cancelDisposable;

        // THE NESTED CONFIRM GETS ITS OWN SUBSCRIPTION, taken while it is up and dropped when it
        // closes. It is a plain element rather than a View, so nothing else would give Back a way
        // to tell the two apart - and SubscribeCancelWindow hands the press to the most recently
        // subscribed window, which is exactly the order these two are opened in.
        private IDisposable _confirmCancelDisposable;

        private readonly CompositeDisposable _disposables = new(8);

        public LevelBackupsView(ViewManager manager, EditorService editor, GameData gameData,
            FileSystemService fileSystem, ILocalizedText loc, BusyGateService busy, ScreenPanel panel,
            UnsavedChangesGuard unsavedChanges, VisualElement root,
            KeybindingsService keybindings) : base(root)
        {
            _keybindings = keybindings;
            _manager = manager;
            _editor = editor;
            _unsavedChanges = unsavedChanges;
            _gameData = gameData;
            _fileSystem = fileSystem;
            _loc = loc;

            _list = Root.Q<ListView>("backups-list");
            _empty = Root.Q<Label>("backups-empty");
            _openFolder = Root.Q<Button>("backups-open-folder");
            _refresh = Root.Q<Button>("backups-refresh");
            _cancel = Root.Q<Button>("cancel");
            _close = Root.Q<Button>("close");

            _confirmWindow = panel.Root.Q<VisualElement>("backups-confirm-window");
            _confirmMessage = _confirmWindow.Q<Label>("backups-confirm-message");
            _confirm = _confirmWindow.Q<Button>("backups-confirm");
            _confirmCancel = _confirmWindow.Q<Button>("backups-confirm-cancel");
            _confirmClose = _confirmWindow.Q<Button>("backups-confirm-close");

            _list.itemsSource = _backups;
            _list.makeItem = MakeItem;
            _list.bindItem = BindItem;
            _list.selectionType = SelectionType.None;

            _confirmBusy = new BusyButtonView(busy, _confirm);
            _restoreRunner = new AsyncRunner<ClickEvent>(Restore);

            CloseConfirm();
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();

            _openFolder.SubscribeCallback<ClickEvent>(OnOpenFolderClicked).AddTo(_disposables);
            _refresh.SubscribeCallback<ClickEvent>(OnRefreshClicked).AddTo(_disposables);
            _cancel.SubscribeCallback<ClickEvent>(OnCloseClicked).AddTo(_disposables);
            _close.SubscribeCallback<ClickEvent>(OnCloseClicked).AddTo(_disposables);
            Root.SubscribeBackdropClose(Hide).AddTo(_disposables);

            _confirm.SubscribeCallback<ClickEvent>(_restoreRunner.CallAsync).AddTo(_disposables);
            _confirmCancel.SubscribeCallback<ClickEvent>(OnConfirmCancelClicked).AddTo(_disposables);
            _confirmClose.SubscribeCallback<ClickEvent>(OnConfirmCancelClicked).AddTo(_disposables);
            _confirmWindow.SubscribeBackdropClose(CloseConfirm).AddTo(_disposables);

            _confirmBusy.Register().AddTo(_disposables);
            _restoreRunner.AddTo(_disposables);
        }

        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _confirmCancelDisposable?.Dispose();
            _cancelDisposable?.Dispose();
            _disposables.Dispose();
        }

        // Escape closes it, subscribed while shown and dropped when hidden - the shape every
        // modal in this project uses, see KeybindingsService.SubscribeCancelWindow.
        protected override void ShowImpl()
        {
            base.ShowImpl();
            _cancelDisposable = _keybindings.SubscribeCancelWindow(Hide);
            Refresh();
        }

        // A window that stays closed for most of a session, and nothing in it lives on the
        // scheduler - the two conditions Docs/Plans/UI_PANEL_COST_PLAN.md sets for this.
        protected override bool DetachWhenHidden => true;

        // The confirmation is a child of this view's decision, not of its element, so closing the
        // browser has to take it with it - otherwise it would be left floating over the tab behind.
        protected override void HideImpl()
        {
            base.HideImpl();
            CloseConfirm();
            _cancelDisposable?.Dispose();
            _cancelDisposable = null;
        }

        /// <summary> Opens the browser on the currently open level's backups. </summary>
        public void Open() => Show();

        private void OnRefreshClicked(ClickEvent evt) => Refresh();

        // The folder is where a restore that this modal cannot express happens: copying a copy out
        // to keep it, or putting one somewhere else entirely. It is deliberately NOT created on
        // demand - a level with no backups yet has nothing to look at, and an empty folder minted by
        // a button press is a worse answer than the button being unavailable.
        private void OnOpenFolderClicked(ClickEvent evt)
        {
            var directory = GetBackupsDirectory();
            if (directory == null || !directory.Exists) return;

            _fileSystem.OpenFolder(directory.FullName);
        }

        private DirectoryInfo GetBackupsDirectory() => _gameData.MetaInfo.IsValid()
            ? PathUtils.GetBackupsDirectoryInfo(_gameData.MetaInfo.Meta.LevelId)
            : null;

        private void OnCloseClicked(ClickEvent evt) => Hide();
        private void OnConfirmCancelClicked(ClickEvent evt) => CloseConfirm();

        private void Refresh()
        {
            _backups.Clear();

            var directory = GetBackupsDirectory();
            if (directory != null)
                _backups.AddRange(LevelBackupService.GetBackups(_gameData.MetaInfo.Meta.LevelId));

            _list.RefreshItems();

            var any = _backups.Count > 0;
            _empty.style.display = new StyleEnum<DisplayStyle>(any ? DisplayStyle.None : DisplayStyle.Flex);
            _list.style.display = new StyleEnum<DisplayStyle>(any ? DisplayStyle.Flex : DisplayStyle.None);

            // Two separate reasons to be unavailable, and both are real: no way to reveal a folder
            // in an OS file browser (Android has no Storage Access Framework equivalent of "show me
            // this folder"), or a level that has never been backed up, whose folder does not exist.
            _openFolder.SetEnabled(_fileSystem.CanRevealFolder && directory is { Exists: true });
        }

        // A row IS the button, rather than a label with a button beside it: the row has exactly one
        // thing to do, and a target the width of the modal is the one that works under a finger.
        private static VisualElement MakeItem()
        {
            var button = new Button { text = string.Empty };
            button.AddToClassList("btn1");
            button.style.flexGrow = 1;
            return button;
        }

        private void BindItem(VisualElement element, int index)
        {
            var button = (Button)element;
            var backup = _backups[index];

            button.text = backup.Name;

            // `clickable` is replaced rather than a callback added: the element is pooled, so a row
            // rebound to another file would otherwise keep firing for the one it used to hold.
            button.clickable = new Clickable(() => OpenConfirm(backup));
        }

        private void OpenConfirm(FileInfo backup)
        {
            _pending = backup;
            _confirmMessage.text = _loc.Get("level_backups_confirm-message", backup.Name);
            _confirmWindow.style.display = new StyleEnum<DisplayStyle>(DisplayStyle.Flex);
            _confirmCancelDisposable?.Dispose();
            _confirmCancelDisposable = _keybindings.SubscribeCancelWindow(CloseConfirm);
        }

        private void CloseConfirm()
        {
            _pending = null;
            _confirmWindow.style.display = new StyleEnum<DisplayStyle>(DisplayStyle.None);
            _confirmCancelDisposable?.Dispose();
            _confirmCancelDisposable = null;
        }

        // Both modals close and so does the whole screen: every tab behind them reads the level that
        // has just been replaced, and the author asked for the restored one, not for a settings
        // screen describing it.
        private async UniTask Restore(ClickEvent evt, CancellationToken token)
        {
            var backup = _pending;
            if (backup == null) return;

            // TWO DIFFERENT LOSSES, hence two questions. The confirmation already up asks about the
            // FILE being replaced; this one asks about the edits in memory, which the reload after a
            // restore throws away and which the confirmation's own text could only warn about. Asked
            // after it, so the author is not made to answer about unsaved work for a restore they
            // then cancel.
            if (!await _unsavedChanges.ConfirmReplaceAsync(token)) return;

            await _editor.RestoreBackupAsync(backup, token);

            CloseConfirm();
            Hide();
            _manager.Hide<LevelSettingsView>();
        }
    }
}
