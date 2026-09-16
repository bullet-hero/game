using System;
using System.Collections.Generic;
using System.Linq;
using BH.Services.Root.Models;
using BH.Services.Root.Services;
using BH.Services.Shared;
using BH.Shared.Extensions;
using BH.Shared.Logging;
using SimpleUITK;
using UniRx;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.ViewsUnmanaged
{
    // A MODAL, not the left panel's third tab any more. The console competed with the hierarchy for
    // a docked panel it only ever needed in bursts - a load report, a generator's result, an import
    // warning - and lost, so the panel it shared stayed on Hierarchy and the log was read by opening
    // a tab and closing it again. A modal is the shape that matches: it is asked for, it covers the
    // screen while it is up, and the rows can be twice the size a 25%-wide docked panel allowed.
    //
    // The ENTRIES are collected whether or not it is open - the subscription lives in
    // InitializeImpl, which runs once at scope construction - but the ListView is only refreshed
    // while it is visible. A hidden ListView rebuilding a row per logged line is work nobody can
    // see, and Open() rebuilds from the list anyway.

    /// <summary> The editor console: everything <see cref="UserLogger"/> recorded this session. </summary>
    public class LogView : View
    {
        private readonly UserLogger _logger;
        private readonly UserLoggerSettings _loggerSettings;
        private readonly KeybindingsService _keybindings;

        private readonly Button _options;
        private readonly Button _clear;
        private readonly Button _close;
        private readonly ListView _logList;

        private readonly List<UserLogger.Entry> _entries;

        private IDisposable _cancelDisposable;

        private readonly CompositeDisposable _disposables;

        public LogView(UserLogger logger, UserLoggerSettings loggerSettings,
            KeybindingsService keybindings, VisualElement root) : base(root)
        {
            _logger = logger;
            _loggerSettings = loggerSettings;
            _keybindings = keybindings;

            _options = Root.Q<Button>("options");
            _clear = Root.Q<Button>("clear");
            _close = Root.Q<Button>("close");
            _logList = Root.Q<ListView>("log-list");

            _entries = new List<UserLogger.Entry>(loggerSettings.Capacity);

            _logList.bindItem = BindItem;
            _logList.unbindItem = UnbindItem;
            _logList.itemsSource = _entries;
            _logList.selectionChanged += ListViewOnItemsSelected;

            _disposables = new CompositeDisposable(6);
        }

        private void BindItem(VisualElement element, int index)
        {
            var logo = element.Q<Image>("message-type");
            var label = element.Q<Label>("message-text");
            var copy = element.Q<Button>("message-copy");

            // Debug.Log($"{index}");
            var entry = _entries[index];
            logo.style.backgroundImage = new StyleBackground(
                Background.FromVectorImage(_loggerSettings.Textures[(int)entry.Type]));
            logo.style.backgroundColor = _loggerSettings.Colors[(int)entry.Type];
            label.text = entry.GetLogText(_logger.Text);

            EventCallback<ClickEvent> clickHandler = _ =>
            {
                GUIUtility.systemCopyBuffer = label.text;
                BHLogger.Log<LogView>($"Copy log \"{label.text}\"");
            };

            copy.RegisterCallback(clickHandler);
            copy.userData = clickHandler;
        }

        private void UnbindItem(VisualElement element, int index)
        {
            var copy = element.Q<Button>("message-copy");

            if (copy.userData is EventCallback<ClickEvent> handler)
            {
                copy.UnregisterCallback(handler);
                copy.userData = null;
            }
        }

        private void ListViewOnItemsSelected(IEnumerable<object> selectedItems)
        {
            var entries = selectedItems.Select(item => (UserLogger.Entry)item);
            Debug.Log($"Selection={string.Join(" | ", entries.Select(entry => entry.Text))}");
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            _options.SubscribeCallback<ClickEvent>(OptionsClicked).AddTo(_disposables);
            _clear.SubscribeCallback<ClickEvent>(ClearClicked).AddTo(_disposables);
            _close.SubscribeCallback<ClickEvent>(_ => Hide()).AddTo(_disposables);
            Root.SubscribeBackdropClose(Hide).AddTo(_disposables);
            _logger.OnLogged.Subscribe(OnLogged).AddTo(_disposables);
            Root.SubscribeCallback<FocusOutEvent>(OnFocusOut).AddTo(_disposables);
        }

        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _cancelDisposable?.Dispose();
            _disposables.Dispose();
        }

        // Escape closes it, subscribed while shown and dropped when hidden - the same shape every
        // other modal in this folder uses (ClipboardView/EditorSettingsView).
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
            _logList.ClearSelection();
        }

        /// <summary> Shows the console with whatever has been logged so far. </summary>
        public void Open()
        {
            _logList.RefreshItems();
            Show();
        }

        private void OnLogged(UserLogger.Entry entry)
        {
            _entries.Insert(0, entry);
            if (!IsVisible) return; // Open() rebuilds from _entries - nothing is lost by waiting

            _logList.RefreshItems();

            var newIndices = _logList.selectedIndices.Select(i => i + 1);
            _logList.SetSelectionWithoutNotify(newIndices);
        }

        private void OptionsClicked(ClickEvent evt)
        {
        }

        private void ClearClicked(ClickEvent evt)
        {
            // if (_logList.selectedIndex == -1)
            {
                _entries.Clear();
                _logList.RefreshItems();
            }
            // else
            {
                // foreach (var index in _logList.selectedIndices)
                // _entries.RemoveAt(index);
            }
        }

        private void OnFocusOut(FocusOutEvent evt) => _logList.ClearSelection();
    }
}