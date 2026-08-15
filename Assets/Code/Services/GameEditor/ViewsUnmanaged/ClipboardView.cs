using System;
using BH.SDK.Models.Clipboard;
using BH.SDK.Serialization;
using BH.Services.GameEditor.Models;
using BH.Services.GameEditor.Services;
using BH.Services.GameEditor.Utils;
using BH.Services.Root.Services;
using BH.Services.Shared;
using BH.Shared.Extensions;
using SimpleUITK;
using UniRx;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.ViewsUnmanaged
{
    /// <summary>
    /// The clipboard's serialized-exchange modal: shows what each timeline's buffer holds, and
    /// moves the whole set through the SYSTEM clipboard as JSON. Ctrl+C/V never come here - those
    /// act on one timeline's buffer directly (see <see cref="ClipboardService"/>); this is the one
    /// place the buffers leave the process at all.
    /// </summary>
    public class ClipboardView : View
    {
        // Success and failure are both worth showing HERE rather than only in the editor console:
        // this modal is the one place the clipboard's own state is on screen, and the actions it
        // offers (serialize out, parse back in, drop everything) are exactly the ones whose outcome
        // is invisible otherwise. The colours are inline because Rule 6 forbids editing the existing
        // stylesheets, and a result line needs to read as one at a glance.
        private static readonly Color SuccessColor = new(0.52f, 0.94f, 0.67f);
        private static readonly Color ErrorColor = new(0.97f, 0.44f, 0.44f);

        private readonly ClipboardService _clipboard;
        private readonly SerializationService _serialization;
        private readonly KeybindingsService _keybindings;
        private readonly UserLogger _logger;

        private readonly Label _result;

        private IDisposable _cancelDisposable;

        private readonly Label _statusLevel;
        private readonly Label _statusLocal;
        private readonly Label _statusAudio;
        private readonly Label _statusEvents;
        private readonly Label _statusPrefab;

        private readonly Button _clear;
        private readonly Button _copy;
        private readonly Button _paste;
        private readonly Button _close;

        private readonly CompositeDisposable _disposables = new(6);

        public ClipboardView(ClipboardService clipboard, SerializationService serialization,
            KeybindingsService keybindings, UserLogger logger, VisualElement root) : base(root)
        {
            _clipboard = clipboard;
            _serialization = serialization;
            _keybindings = keybindings;
            _logger = logger;

            _result = Root.Q<Label>("clipboard-result");
            _statusLevel = Root.Q<Label>("clipboard-status-level");
            _statusLocal = Root.Q<Label>("clipboard-status-local");
            _statusAudio = Root.Q<Label>("clipboard-status-audio");
            _statusEvents = Root.Q<Label>("clipboard-status-events");
            _statusPrefab = Root.Q<Label>("clipboard-status-prefab");

            _clear = Root.Q<Button>("clipboard-clear");
            _copy = Root.Q<Button>("clipboard-copy");
            _paste = Root.Q<Button>("clipboard-paste");
            _close = Root.Q<Button>("close");
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            _clear.SubscribeCallback<ClickEvent>(OnClearClicked).AddTo(_disposables);
            _copy.SubscribeCallback<ClickEvent>(OnCopyClicked).AddTo(_disposables);
            _paste.SubscribeCallback<ClickEvent>(OnPasteClicked).AddTo(_disposables);
            _close.SubscribeCallback<ClickEvent>(_ => Hide()).AddTo(_disposables);

            _clipboard.Changed.Subscribe(_ => Refresh()).AddTo(_disposables);
            // Every outcome flows through the service, Ctrl+C/V included, so a result the author
            // produced with the keyboard while this modal is up shows here too.
            _clipboard.Reported.Subscribe(ShowResult).AddTo(_disposables);
        }
        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _cancelDisposable?.Dispose();
            _disposables.Dispose();
        }

        // Escape closes it, subscribed while shown and dropped when hidden - the same shape every
        // other modal in this folder uses (EditorSettingsView/LevelSettingsView).
        protected override void ShowImpl()
        {
            base.ShowImpl();
            _cancelDisposable = _keybindings.SubscribeCancel(_ => Hide());
        }
        protected override void HideImpl()
        {
            base.HideImpl();
            _cancelDisposable?.Dispose();
            _cancelDisposable = null;
        }

        public void Open()
        {
            ClearResult();
            Refresh();
            Show();
        }

        private void Refresh()
        {
            var buffer = _clipboard.Buffer;

            _statusLevel.text = $"Level: {ClipboardDomainPolicy.Describe(buffer, ClipboardDomain.Objects)}";
            _statusLocal.text = $"Local: {ClipboardDomainPolicy.Describe(buffer, ClipboardDomain.LocalKeys)}";
            _statusAudio.text = $"Audio: {ClipboardDomainPolicy.Describe(buffer, ClipboardDomain.AudioTracks)}";
            _statusEvents.text = $"Events: {ClipboardDomainPolicy.Describe(buffer, ClipboardDomain.EventKeys)}";
            _statusPrefab.text = $"Prefab: {ClipboardDomainPolicy.Describe(buffer, ClipboardDomain.PrefabObjects)}";

            _clear.SetEnabled(_clipboard.HasAnyContent);
            _copy.SetEnabled(_clipboard.HasAnyContent);
        }

        private void ShowResult(ClipboardReport report) => ShowResult(report.Text, report.IsError);
        private void ShowResult(string text, bool isError)
        {
            _result.text = text;
            _result.style.color = isError ? ErrorColor : SuccessColor;
        }
        private void ClearResult()
        {
            _result.text = string.Empty;
            _result.style.color = StyleKeyword.Null;
        }

        private void OnClearClicked(ClickEvent evt)
        {
            _clipboard.ClearAll(); // reports its own outcome through Reported
            Refresh();
        }

        private void OnCopyClicked(ClickEvent evt)
        {
            try
            {
                GUIUtility.systemCopyBuffer = _serialization.SerializeData(_clipboard.Buffer);
                ShowResult("Copied every buffer to the system clipboard.", false);
            }
            catch (Exception exception)
            {
                // Serializing the clipboard is the one thing here that should never fail, so a
                // failure is worth the console as well as the line above.
                _logger.Error($"Clipboard: could not serialize the buffers - {exception.Message}");
                ShowResult($"Could not serialize the buffers - {exception.Message}", true);
            }
        }

        // The system clipboard holds whatever the user last copied ANYWHERE, so "this is not our
        // JSON" is the ordinary case rather than an error condition - it reports and leaves the
        // buffers exactly as they were.
        private void OnPasteClicked(ClickEvent evt)
        {
            var json = GUIUtility.systemCopyBuffer;
            if (string.IsNullOrWhiteSpace(json))
            {
                ShowResult("The system clipboard is empty.", true);
                return;
            }

            ClipboardData imported;
            try
            {
                imported = _serialization.DeserializeData<ClipboardData>(json);
            }
            catch (Exception exception)
            {
                ShowResult($"The system clipboard does not hold clipboard data - {exception.Message}", true);
                return;
            }

            if (imported == null)
            {
                ShowResult("The system clipboard does not hold clipboard data.", true);
                return;
            }

            _clipboard.ReplaceAll(imported);
            _clipboard.PasteAll(); // reports its own outcome through Reported
            Refresh();
        }
    }
}
