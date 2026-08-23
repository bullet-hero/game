using System;
using System.IO;
using BH.Core.Utils;
using BH.SDK.Models;
using BH.Services.Root.Models;
using BH.Services.Shared.Localization;
using BH.Services.Root.Services;
using BH.Services.Shared;
using BH.Shared.Extensions;
using SimpleUITK;
using UniRx;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace BH.Services.Root.Views
{
    // Crash/error overlay, registered per-scope exactly like SettingsView (see root CLAUDE.md's
    // Composition root / Services.Shared's SettingsView note) - one instance per screen, all fed
    // by the single app-wide ErrorReportService living in RootScope. Shows the latest report and
    // lets the player copy it or save it to disk to send to the developer (no backend/upload yet -
    // see VERSION-UPDATE-adjacent discussion, this is the local-report MVP).
    public class ErrorView : View
    {
        private readonly ErrorReportService _errorReportService;
        private readonly ILocalizedText _loc;
        private readonly KeybindingsService _keybindings;

        private readonly Label _message;
        private readonly TextField _report;
        private readonly Label _status;
        private readonly Button _copy;
        private readonly Button _save;
        private readonly Button _openReportsFolder;
        private readonly Button _continue;

        private readonly CompositeDisposable _disposables;

        private ErrorReport _current;

        public ErrorView(ErrorReportService errorReportService, KeybindingsService keybindings, ILocalizedText loc,
            VisualElement root) : base(root)
        {
            _loc = loc;
            _errorReportService = errorReportService;
            _keybindings = keybindings;

            _message = Root.Q<Label>("message");
            _report = Root.Q<TextField>("report");
            _status = Root.Q<Label>("status");
            _copy = Root.Q<Button>("copy");
            _save = Root.Q<Button>("save");
            _openReportsFolder = Root.Q<Button>("open-reports-folder");
            _continue = Root.Q<Button>("continue");

            _report.isReadOnly = true;

            _disposables = new CompositeDisposable(4);
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();

            _errorReportService.OnError.Subscribe(OnErrorReported).AddTo(_disposables);
            _copy.SubscribeCallback<ClickEvent>(CopyToClipboard).AddTo(_disposables);
            _save.SubscribeCallback<ClickEvent>(SaveToFile).AddTo(_disposables);
            _openReportsFolder.SubscribeCallback<ClickEvent>(OpenReportsFolder).AddTo(_disposables);
            _continue.SubscribeCallback<ClickEvent>(Close).AddTo(_disposables);
        }
        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _disposables.Dispose();
        }

        private IDisposable _cancelDisposable;
        protected override void ShowImpl()
        {
            base.ShowImpl();
            _cancelDisposable = _keybindings.SubscribeCancel(Close);
        }
        protected override void HideImpl()
        {
            base.HideImpl();
            _cancelDisposable?.Dispose();
        }

        private void OnErrorReported(ErrorReport report)
        {
            // Don't interrupt/overwrite a report the player is currently reading - the ring
            // buffer inside the report text already carries earlier log entries anyway.
            if (IsVisible) return;

            // Reports arrive from a log callback, which keeps firing while the app is being torn down -
            // and a screen whose panel has already released its elements throws on every write here,
            // turning one logged exception into a second one raised inside the handler for the first.
            // An element outside a panel is on nobody's screen, so there is nothing to show anyway.
            if (Root?.panel == null) return;

            _current = report;
            _message.text = report.Message;
            _report.value = report.FullText;
            _status.text = string.Empty;

            Show();
        }

        private void Close() => Manager.Back();
        private void Close(ClickEvent e) => Manager.Back();

        private void CopyToClipboard(ClickEvent e)
        {
            GUIUtility.systemCopyBuffer = _current.FullText;
            _status.text = _loc.Get("root_error_copied");
        }
        private void SaveToFile(ClickEvent e)
        {
            var directory = PathUtils.GetPath(BasePathType.PersistentData, FileNames.ReportsDirectory);
            Directory.CreateDirectory(directory);

            var fileName = $"report_{_current.Time:yyyyMMdd_HHmmss}.txt";
            var path = Path.Combine(directory, fileName);
            File.WriteAllText(path, _current.FullText);

            _status.text = $"Saved to {path}";
        }
        private void OpenReportsFolder(ClickEvent e)
        {
            var directory = PathUtils.GetPath(BasePathType.PersistentData, FileNames.ReportsDirectory);
            Directory.CreateDirectory(directory);
            PathUtils.OpenFolder(directory);
        }
    }
}
