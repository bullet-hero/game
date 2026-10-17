using System;
using System.Collections.Generic;
using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.Values;
using BH.SDK.Utils;
using BH.Services.Shared;
using BH.Shared.Extensions;
using SimpleUITK;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.Inspector.Contextual
{
    /// <summary>
    /// Modal editor for a StringLocalized list of (language, text) entries, opened by StringValueView. Unlike
    /// the pickers it live-applies every row edit through onChanged; Cancel and Close just hide.
    /// </summary>
    public class StringLocalizedEditorView : View
    {
        // Not Root: this view is registered on the TEMPLATE CONTAINER, and the dim backdrop is the
        // instance inside it - a press lands on that, never on the container wrapping it.
        private readonly VisualElement _backdrop;

        private readonly VisualElement _rows;
        private readonly Button _addLanguage;
        private readonly Button _cancel;
        private readonly Button _close;

        private readonly List<StringLanguage> _current = new();
        private readonly KeybindingsService _keybindings;
        private IDisposable _cancelDisposable;

        private readonly CompositeDisposable _disposables = new(4);
        private Action<IString> _onChanged;

        public StringLocalizedEditorView(VisualElement root, KeybindingsService keybindings) : base(root)
        {
            _keybindings = keybindings;
            _backdrop = Root.Q<VisualElement>("string-localized-editor-view");
            _rows = Root.Q<VisualElement>("string-localized-rows");
            _addLanguage = Root.Q<Button>("string-localized-add");
            _cancel = Root.Q<Button>("cancel");
            _close = Root.Q<Button>("close");
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            _addLanguage.SubscribeCallback<ClickEvent>(OnAddClicked).AddTo(_disposables);
            _cancel.SubscribeCallback<ClickEvent>(OnCloseClicked).AddTo(_disposables);
            _close.SubscribeCallback<ClickEvent>(OnCloseClicked).AddTo(_disposables);
            _backdrop.SubscribeBackdropClose(Hide).AddTo(_disposables);
        }

        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _cancelDisposable?.Dispose();
            _disposables.Dispose();
        }

        // A window that stays closed for most of a session, and nothing in it lives on the
        // scheduler - the two conditions Docs/Plans/UI_PANEL_COST_PLAN_COMPLETED.md sets for this.
        protected override bool DetachWhenHidden => true;

        // A root-level modal in EditorRoot.uxml, beside the three screens rather than inside one, so
        // nothing but this keeps it above the screen that opened it - see ViewStackOrder.
        protected override ViewStackOrder StackOrderOnShow => ViewStackOrder.Front;

        // Escape closes it, subscribed while shown and dropped when hidden - the shape every
        // modal in this project uses, see KeybindingsService.SubscribeCancelWindow.
        protected override void ShowImpl()
        {
            base.ShowImpl();
            _cancelDisposable = _keybindings.SubscribeCancelWindow(Hide);
        }

        protected override void HideImpl()
        {
            base.HideImpl();
            _cancelDisposable?.Dispose();
            _cancelDisposable = null;
            _onChanged = null;
            _current.Clear();
            _rows.Clear();
        }

        /// <summary> Opens the editor for a StringLocalized value (any other IString is treated as empty), invoking onChanged with a brand-new StringLocalized after every row edit/add/remove until Cancel/Close. </summary>
        public void Open(IString current, Action<IString> onChanged)
        {
            _current.Clear();
            if (current is StringLocalized localized)
                foreach (var entry in localized.Strings)
                    _current.Add(entry.Copy());

            _onChanged = onChanged;
            Rebuild();
            Show();
        }

        private void Rebuild()
        {
            _rows.Clear();
            for (var i = 0; i < _current.Count; i++)
                _rows.Add(CreateRow(i));
        }

        // Rows are only (re)created when the entry count changes; a text or code edit mutates _current[index]
        // in place without rebuilding, so typing keeps its focus and cursor.
        private VisualElement CreateRow(int index)
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.marginBottom = 2;

            var code = new TextField { value = _current[index].LanguageCode, isDelayed = true };
            code.AddToClassList("field1");
            code.style.width = 80;

            var text = new TextField { value = _current[index].Value, multiline = true, isDelayed = true };
            text.AddToClassList("searchfield1");
            text.style.flexGrow = 1;
            text.style.minHeight = 40;

            var remove = new Button(() => OnRemoveClicked(index)) { text = "X" };
            remove.AddToClassList("btn-check-dangerous1");
            remove.style.width = 32;

            // The class' 10px side padding plus 4px of border leaves 4px for an "X" that wants 18: zeroed,
            // not widened, since the size keeps this a delete cross beside a field.
            remove.style.paddingLeft = 0;
            remove.style.paddingRight = 0;

            code.RegisterValueChangedCallback(evt => OnCodeChanged(index, evt.newValue));
            text.RegisterValueChangedCallback(evt => OnTextChanged(index, evt.newValue));

            row.Add(code);
            row.Add(text);
            row.Add(remove);
            return row;
        }

        private void OnCodeChanged(int index, string newCode)
        {
            _current[index] = new StringLanguage(newCode, _current[index].Value);
            Commit();
        }

        private void OnTextChanged(int index, string newText)
        {
            _current[index] = new StringLanguage(_current[index].LanguageCode, newText);
            Commit();
        }

        private void OnAddClicked(ClickEvent evt)
        {
            _current.Add(new StringLanguage(string.Empty, string.Empty));
            Rebuild();
            Commit();
        }

        private void OnRemoveClicked(int index)
        {
            _current.RemoveAt(index);
            Rebuild();
            Commit();
        }

        private void OnCloseClicked(ClickEvent evt) => Hide();

        private void Commit() => _onChanged?.Invoke(new StringLocalized(_current.CopyList()));
    }
}