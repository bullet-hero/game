using System;
using System.IO;
using BH.Core.Utils;
using BH.SDK.Models;
using BH.Services.Root.Models;
using BH.Shared.Localization;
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
    // Crash/error overlay, one app-wide instance fed by ErrorReportService. The player copies or saves the
    // report locally; there is no upload backend, by decision.
    public class ErrorView : View
    {
        private readonly ErrorReportService _errorReportService;
        private readonly ILocalizedText _loc;
        private readonly KeybindingsService _keybindings;
        private readonly GameData _gameData;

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
            GameData gameData, VisualElement root) : base(root)
        {
            _loc = loc;
            _errorReportService = errorReportService;
            _keybindings = keybindings;
            _gameData = gameData;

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
            _cancelDisposable = _keybindings.SubscribeCancelWindow(Close);
        }

        // A window that stays closed for most of a session, and nothing in it lives on the
        // scheduler - the two conditions Docs/Plans/UI_PANEL_COST_PLAN_COMPLETED.md sets for this.
        protected override bool DetachWhenHidden => true;

        protected override void HideImpl()
        {
            base.HideImpl();
            _cancelDisposable?.Dispose();
        }

        private void OnErrorReported(ErrorReport report)
        {
            // The report is built and logged either way; the setting only decides whether the window is
            // raised, so turning it off cannot hide an error from a bug report. A missing settings object
            // alerts (the model's default).
            var settings = _gameData?.Settings?.Interface;
            if (settings != null && !settings.AlertOnException) return;

            // Don't interrupt/overwrite a report the player is currently reading - the ring
            // buffer inside the report text already carries earlier log entries anyway.
            if (IsVisible) return;

            // Reports keep arriving from the log callback during teardown, and a released panel throws on
            // every write: a second exception inside the handler for the first. No panel means nobody's
            // screen.
            if (HostPanel == null) return;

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

            _status.text = _loc.Get("root_error_saved-to", path);
        }

        private void OpenReportsFolder(ClickEvent e)
        {
            var directory = PathUtils.GetPath(BasePathType.PersistentData, FileNames.ReportsDirectory);
            Directory.CreateDirectory(directory);
            PathUtils.OpenFolder(directory);
        }
    }
}