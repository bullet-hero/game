using System;
using BH.SDK.Models.Clipboard;
using BH.SDK.Serialization;
using BH.SDK.Versions;
using BH.Services.GameEditor.Models;
using BH.Services.GameEditor.Services;
using BH.Services.GameEditor.Utils;
using BH.Services.Root.Services;
using BH.Services.Shared;
using BH.Services.Shared.ViewsUnmanaged;
using BH.Shared.Extensions;
using BH.Shared.Localization;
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
        private readonly GameData _gameData;

        private readonly Label _result;

        private IDisposable _cancelDisposable;

        private readonly Label _statusLevel;
        private readonly Label _statusLocal;
        private readonly Label _statusAudio;
        private readonly Label _statusEvents;
        private readonly Label _statusPrefab;

        private readonly Button _clear;
        private readonly Button _serializeCopy;
        private readonly Button _deserializePaste;
        private readonly Button _close;

        private readonly CompositeDisposable _disposables = new(6);

        private readonly ILocalizedText _text;

        private readonly UpdateRequiredView _updateRequired;

        public ClipboardView(ClipboardService clipboard, SerializationService serialization,
            KeybindingsService keybindings, UserLogger logger, GameData gameData,
            ILocalizedText text, UpdateRequiredView updateRequired, VisualElement root) : base(root)
        {
            _updateRequired = updateRequired;
            _text = text;
            _clipboard = clipboard;
            _serialization = serialization;
            _keybindings = keybindings;
            _logger = logger;
            _gameData = gameData;

            _result = Root.Q<Label>("clipboard-result");
            _statusLevel = Root.Q<Label>("clipboard-status-level");
            _statusLocal = Root.Q<Label>("clipboard-status-local");
            _statusAudio = Root.Q<Label>("clipboard-status-audio");
            _statusEvents = Root.Q<Label>("clipboard-status-events");
            _statusPrefab = Root.Q<Label>("clipboard-status-prefab");

            _clear = Root.Q<Button>("clipboard-clear");
            _serializeCopy = Root.Q<Button>("clipboard-serialize-copy");
            _deserializePaste = Root.Q<Button>("clipboard-deserialize-paste");
            _close = Root.Q<Button>("close");
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            _clear.SubscribeCallback<ClickEvent>(OnClearClicked).AddTo(_disposables);
            _serializeCopy.SubscribeCallback<ClickEvent>(OnSerializeCopyClicked).AddTo(_disposables);
            _deserializePaste.SubscribeCallback<ClickEvent>(OnDeserializePasteClicked).AddTo(_disposables);
            _close.SubscribeCallback<ClickEvent>(_ => Hide()).AddTo(_disposables);
            Root.SubscribeBackdropClose(Hide).AddTo(_disposables);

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
            _cancelDisposable = _keybindings.SubscribeCancelWindow(Hide);
        }

        // A window that stays closed for most of a session, and nothing in it lives on the
        // scheduler - the two conditions Docs/Plans/UI_PANEL_COST_PLAN.md sets for this.
        protected override bool DetachWhenHidden => true;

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

            // The COUNT is handed over, never a phrase built here: how a number and its noun
            // agree is the translation's business - Russian picks one of three forms by the number
            // in front of it - so each line is one Smart Format entry taking one argument.
            _statusLevel.text = _text.Get("editor_clipboard-status_level",
                ClipboardDomainPolicy.CountOf(buffer, ClipboardDomain.Objects));
            _statusLocal.text = _text.Get("editor_clipboard-status_local",
                ClipboardDomainPolicy.CountOf(buffer, ClipboardDomain.LocalKeys));
            _statusAudio.text = _text.Get("editor_clipboard-status_audio",
                ClipboardDomainPolicy.CountOf(buffer, ClipboardDomain.AudioTracks));
            _statusEvents.text = _text.Get("editor_clipboard-status_events",
                ClipboardDomainPolicy.CountOf(buffer, ClipboardDomain.EventKeys));
            _statusPrefab.text = _text.Get("editor_clipboard-status_prefab",
                ClipboardDomainPolicy.CountOf(buffer, ClipboardDomain.PrefabObjects));

            _clear.SetEnabled(_clipboard.HasAnyContent);
            _serializeCopy.SetEnabled(_clipboard.HasAnyContent);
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

        // THE CLIPBOARD CARRIES TEXT, and that is why there is no format setting to read here: a
        // blob has no text form and the indented JSON mode is retired, so the choice was between
        // JSON and JSON. EditorSerializationSettings.CopyMode was removed for it.
        private void OnSerializeCopyClicked(ClickEvent evt)
        {
            try
            {
                GUIUtility.systemCopyBuffer = _serialization.SerializeData(_clipboard.Buffer);
                ShowResult(_text.Get("editor_clipboard_system-copied"), false);
            }
            catch (Exception exception)
            {
                // Serializing the clipboard is the one thing here that should never fail, so a
                // failure is worth the console as well as the line above.
                _logger.Error($"Clipboard: could not serialize the buffers - {exception.Message}");
                // The exception's own message stays English - it comes from the serializer, not
                // from us, and it is what a bug report has to carry verbatim.
                ShowResult(_text.Get("editor_clipboard_serialize-failed", exception.Message), true);
            }
        }

        // The system clipboard holds whatever the user last copied ANYWHERE, so "this is not our
        // JSON" is the ordinary case rather than an error condition - it reports and leaves the
        // buffers exactly as they were.
        //
        // It fills the BUFFERS and stops there - nothing reaches the level. Deserializing and
        // pasting are two decisions, and merging them took the second one away from the author:
        // where each section lands depends on the playhead and the active scope, so an import that
        // also pasted wrote into the level at whatever moment the author happened to press a button
        // in a settings-shaped modal. Now the import is just the buffers arriving, and Ctrl+V on the
        // timeline the author actually wants is what puts anything into the level.
        private void OnDeserializePasteClicked(ClickEvent evt)
        {
            var json = GUIUtility.systemCopyBuffer;
            if (string.IsNullOrWhiteSpace(json))
            {
                ShowResult(_text.Get("editor_clipboard_system-empty"), true);
                return;
            }

            ClipboardData imported;
            try
            {
                imported = _serialization.DeserializeData<ClipboardData>(json);
            }
            catch (NewerGenerationException)
            {
                // Ours, and from a newer build: not "not ours", which would send the author looking
                // for a different mistake.
                _updateRequired.Open(UpdateRequiredReason.Clipboard);
                return;
            }
            catch (Exception exception)
            {
                ShowResult(_text.Get("editor_clipboard_system-not-ours-detail", exception.Message), true);
                return;
            }

            if (imported == null)
            {
                ShowResult(_text.Get("editor_clipboard_system-not-ours"), true);
                return;
            }

            _clipboard.ReplaceAll(imported);
            Refresh();
            ShowResult(_text.Get(_clipboard.HasAnyContent
                ? "editor_clipboard_deserialized"
                : "editor_clipboard_deserialized-empty"), !_clipboard.HasAnyContent);
        }
    }
}