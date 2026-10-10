using System;
using System.Collections.Generic;
using BH.SDK.Models.SettingGroups;
using BH.Services.Shared;
using BH.Services.Shared.Keybindings;
using BH.Services.Shared.ViewsUnmanaged;
using BH.Shared.Extensions;
using BH.Shared.Localization;
using SimpleUITK;
using UniRx;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace BH.Services.Root.Views.Keybindings
{
    // Rows are built in code from ShortcutCatalog (it decides how many). Derives from View, not
    // BaseControlsPanelView: that base is wired to Settings.Controls and resets the control session on every
    // write. Nothing saves here (OnAnyChanged, one debounced write); the service is rebuilt on every edit.

    /// <summary> The settings screen's Keybindings tab: one row per catalog shortcut, with capture,
    /// conflict marks and per-row reset. </summary>
    public class KeybindingsView : View
    {
        /// <summary>What a slot shows when the shortcut has no binding in it.</summary>
        private const string EmptySlot = "—";

        /// <summary>Message the whole-tab reset asks with.</summary>
        private const string ConfirmResetKey = "settings_keybindings_confirm-reset";


        private readonly GameData _gameData;
        private readonly KeybindingsService _keybindings;

        private readonly VisualElement _rows;
        private readonly Button _reset;
        private readonly VisualElement _capture;
        private readonly Label _captureLabel;

        private readonly List<Row> _rowViews = new(32);
        private readonly Subject<Unit> _onAnyChanged = new();
        private readonly CompositeDisposable _disposables = new();

        private IDisposable _captureSubscription;
        private Row _capturing;
        private int _capturingSlot;

        private readonly ILocalizedText _text;

        // Rows are built once, in InitializeImpl, and never rebuilt - so a label placed here would
        // stay in the language it was created in. The binder is what makes it follow a change, and
        // it holds the elements weakly, so this view has nothing to unbind on teardown.
        private readonly LocalizedBinder _binder;

        private readonly DangerousActionView _dangerousAction;

        public KeybindingsView(GameData gameData, KeybindingsService keybindings,
            ILocalizedText text, LocalizedBinder binder, DangerousActionView dangerousAction,
            VisualElement root)
            : base(root)
        {
            _text = text;
            _binder = binder;
            _gameData = gameData;
            _keybindings = keybindings;
            _dangerousAction = dangerousAction;

            _rows = Root.Q<VisualElement>("keybindings-rows");
            _reset = Root.Q<Button>("keybindings-reset");
            _capture = Root.Q<VisualElement>("keybindings-capture");
            _captureLabel = Root.Q<Label>("keybindings-capture-label");
        }

        /// <summary> Fires on every edit this tab made. SettingsView owns the save. </summary>
        public IObservable<Unit> OnAnyChanged => _onAnyChanged;

        private KeybindingsSettings Settings => _gameData.Settings.Keybindings;

        protected override void InitializeImpl()
        {
            base.InitializeImpl();

            BuildRows();
            _reset.SubscribeCallback<ClickEvent>(_ => ResetAll()).AddTo(_disposables);

            // A press on the overlay cancels: the only way out on a phone, where Escape and Backspace do not
            // exist. PointerDown, not Click: the press may drift off the Label under the finger.
            _capture.SubscribeCallback<PointerDownEvent>(OnCapturePressed).AddTo(_disposables);

            Push();
        }

        protected override void DisposeImpl()
        {
            base.DisposeImpl();

            EndCapture();
            _disposables.Dispose();
            _onAnyChanged.Dispose();
        }

        /// <summary> Model to UI: every slot's text, plus the conflict marks. </summary>
        public void Push()
        {
            _keybindings.Rebuild();

            var conflicting = ShortcutConflictFinder.FindConflictingIds(_keybindings.Resolved);

            foreach (var row in _rowViews)
            {
                var bindings = _keybindings.GetBindings(row.Id);

                SetSlot(row.Primary, bindings, 0);
                SetSlot(row.Secondary, bindings, 1);

                row.Element.EnableInClassList("keybindings-row--conflict", conflicting.Contains(row.Id));
            }
        }

        #region Rows

        private void BuildRows()
        {
            _rows.Clear();
            _rowViews.Clear();

            var category = string.Empty;
            VisualElement section = null;

            foreach (var entry in ShortcutCatalog.Entries)
            {
                if (section == null || entry.Category != category)
                {
                    category = entry.Category;
                    section = BuildSection(category);
                }

                section.Add(BuildRow(entry));
            }
        }

        private VisualElement BuildSection(string category)
        {
            var section = new VisualElement();
            section.AddToClassList("keybindings-section");

            var title = new Label();
            _binder.BindText(title, ShortcutCatalog.CategoryKey(category));
            title.AddToClassList("text1");
            title.AddToClassList("keybindings-section-title");
            section.Add(title);

            _rows.Add(section);
            return section;
        }

        private VisualElement BuildRow(in ShortcutEntry entry)
        {
            var element = new VisualElement();
            element.AddToClassList("keybindings-row");

            var label = new Label();
            _binder.BindText(label, entry.LabelKey);
            label.AddToClassList("text1");
            label.AddToClassList("keybindings-row-label");
            element.Add(label);

            var primary = Slot();
            var secondary = Slot();
            element.Add(primary);
            element.Add(secondary);

            var reset = new Button { text = "↺" }; // an anticlockwise arrow: restore the default
            reset.AddToClassList("btn1");
            reset.AddToClassList("keybindings-reset-row");
            element.Add(reset);

            var row = new Row(entry.Id, element, primary, secondary);
            _rowViews.Add(row);

            primary.SubscribeCallback<ClickEvent>(_ => BeginCapture(row, 0)).AddTo(_disposables);
            secondary.SubscribeCallback<ClickEvent>(_ => BeginCapture(row, 1)).AddTo(_disposables);
            reset.SubscribeCallback<ClickEvent>(_ => ResetRow(row)).AddTo(_disposables);

            return element;
        }

        private static Button Slot()
        {
            var slot = new Button();
            slot.AddToClassList("btn1");
            slot.AddToClassList("keybindings-slot");
            return slot;
        }

        private static void SetSlot(Button slot, IReadOnlyList<ShortcutBinding> bindings, int index)
        {
            var bound = index < bindings.Count && bindings[index].IsBound;

            slot.text = bound ? ShortcutFormatter.Display(bindings[index]) : EmptySlot;
            slot.EnableInClassList("keybindings-slot--empty", !bound);
        }

        #endregion

        #region Capture

        // The service captures, not this view: it already ticks, it already owns the key table, and
        // it is the only thing that can stop every other shortcut from firing at the key being
        // captured - a view cannot suppress a shortcut it does not own.
        private void BeginCapture(Row row, int slot)
        {
            EndCapture();

            _capturing = row;
            _capturingSlot = slot;

            _captureLabel.text = _text.Get("settings_keybindings-capture_label", LabelOf(row.Id));
            _capture.style.display = DisplayStyle.Flex;

            _keybindings.BeginCapture();
            _captureSubscription = _keybindings.Captured.Subscribe(OnCaptured);
        }

        private void EndCapture()
        {
            _captureSubscription?.Dispose();
            _captureSubscription = null;

            _keybindings.EndCapture();
            _capturing = null;

            if (_capture != null) _capture.style.display = DisplayStyle.None;
        }

        private void OnCapturePressed(PointerDownEvent evt)
        {
            if (_capturing == null) return;

            EndCapture();
            evt.StopPropagation();
        }

        private void OnCaptured(ShortcutBinding binding)
        {
            var row = _capturing;
            var slot = _capturingSlot;
            EndCapture();

            if (row == null) return;

            // Escape is the way out of a capture nobody meant to start, and Backspace is how a slot
            // is emptied - neither can be bound from here, which is the price of having both.
            if (binding.Key == Key.Escape) return;
            if (binding.Key == Key.Backspace)
            {
                Write(row, slot, ShortcutBinding.Unbound);
                return;
            }

            Write(row, slot, binding);
        }

        #endregion

        #region Writing

        private void Write(Row row, int slot, ShortcutBinding binding)
        {
            if (!ShortcutCatalog.TryGet(row.Id, out var entry)) return;

            var current = _keybindings.GetBindings(row.Id);
            var alternates = new List<string>(2);

            for (var i = 0; i < 2; i++)
            {
                var value = i == slot ? binding : (i < current.Count ? current[i] : ShortcutBinding.Unbound);
                if (!value.IsBound) continue;

                var text = value.ToString();
                if (!alternates.Contains(text)) alternates.Add(text);
            }

            var authored = string.Join("|", alternates);

            // A modifiers-only value is legal on a held shortcut and nowhere else - the catalog is
            // what knows which, so the flag is resolved here rather than guessed by the SDK.
            if (!Settings.SetOverride(row.Id, authored, entry.Kind == ShortcutKind.Hold)) return;

            Changed();
        }

        private void ResetRow(Row row)
        {
            if (!Settings.ClearOverride(row.Id)) return;
            Changed();
        }

        // Asked for, with the emptiness check FIRST (no confirm for a no-op). Gated because a bulk rebind
        // cannot be put back; the per-row reset restores one default and stays un-gated.
        private void ResetAll()
        {
            if (Settings.Overrides.Count == 0) return;

            _dangerousAction.Open(_text.Get(ConfirmResetKey), () =>
            {
                Settings.Reset();
                Changed();
            });
        }

        private void Changed()
        {
            Push();
            _onAnyChanged.OnNext(Unit.Default);
        }

        // Resolved rather than taken raw: this is the Smart Format argument of the capture overlay's
        // own sentence, so an English Label here put an English action name inside a Russian line.
        private string LabelOf(string shortcutId)
            => ShortcutCatalog.TryGet(shortcutId, out var entry)
                ? _text.GetOr(entry.LabelKey, entry.Label)
                : shortcutId;

        #endregion

        private class Row
        {
            public readonly string Id;
            public readonly VisualElement Element;
            public readonly Button Primary;
            public readonly Button Secondary;

            public Row(string id, VisualElement element, Button primary, Button secondary)
            {
                Id = id;
                Element = element;
                Primary = primary;
                Secondary = secondary;
            }
        }
    }
}