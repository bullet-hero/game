using System;
using System.Collections.Generic;
using BH.Services.Root.Utils;
using BH.Services.Shared;
using BH.Services.Shared.UI;
using BH.Shared.Extensions;
using BH.Shared.Localization;
using SimpleUITK;
using UniRx;
using UnityEngine;
using UnityEngine.UIElements;
using VContainer.Unity;

namespace BH.Services.Root.ViewsUnmanaged
{
    // The one place a field is typed into on a phone (desktop keeps inline editing): one row pinned to the
    // top, so the soft keyboard cannot cover it. keyboardType is set here once; the sign key exists because
    // NumberPad has no minus. Commit semantics are the field's own (isDelayed commits on Done).

    /// <summary> The on-phone editor for one field: a title, a big text field, and a way out. </summary>
    // IInitializable is load-bearing for the same reason it is on HintWindowView: nothing AddChild's
    // this view, so VContainer calling Initialize() is what runs InitializeImpl and wires the buttons.
    public class FieldInputWindowView : View, IInitializable
    {
        private const string DoneKey = "root_field-input_done";
        private const string CancelKey = "root_field-input_cancel";

        // The five buttons are labelled by icons in FieldInputStyle.uss, not by text, like every other
        // button.

        private readonly ILocalizedText _text;
        private readonly KeybindingsService _keybindings;

        private readonly Label _title;
        private readonly TextField _value;
        private readonly Button _previous;
        private readonly Button _next;
        private readonly Button _sign;
        private readonly Button _stepDown;
        private readonly Button _stepUp;
        private readonly Button _cancel;
        private readonly Button _done;

        private readonly CompositeDisposable _disposables = new(10);
        private IDisposable _cancelDisposable;

        private IReadOnlyList<IFieldInputTarget> _targets = Array.Empty<IFieldInputTarget>();
        private IFieldInputTarget _target;
        private int _index;
        private string _original = string.Empty;

        // Guards the value callback while this view is the one writing into the field - stepping,
        // flipping the sign and opening all set the text, and none of them is the author typing.
        private bool _writing;

        // The soft keyboard follows the field's FOCUS only: Focus() is refused while the bar is display:none
        // (retried per tick), an unrequested blur is the keyboard's own Done/Cancel (close with a commit),
        // and hiding blurs explicitly. Docs/Issues/TEXT_INPUT_HISTORY.md section 10.
        private IVisualElementScheduledItem _focusRequest;
        private bool _hasFocus;
        private bool _selfBlur;
        private int _pressFrame = -1;

        public FieldInputWindowView(ILocalizedText text, KeybindingsService keybindings, VisualElement root)
            : base(root)
        {
            _text = text;
            _keybindings = keybindings;

            _title = Root.Q<Label>("field-input-title");
            _value = Root.Q<TextField>("field-input-value");
            _previous = Root.Q<Button>("field-input-prev");
            _next = Root.Q<Button>("field-input-next");
            _sign = Root.Q<Button>("field-input-sign");
            _stepDown = Root.Q<Button>("field-input-step-down");
            _stepUp = Root.Q<Button>("field-input-step-up");
            _cancel = Root.Q<Button>("field-input-cancel");
            _done = Root.Q<Button>("field-input-done");

        }

        /// <summary> True while a field is being edited here. </summary>
        public bool IsOpen { get; private set; }

        /// <summary> Whether an element belongs to this window. What keeps the service that opens this
        /// from treating the window's own field as one more field to intercept. </summary>
        public bool OwnsElement(VisualElement element)
        {
            for (var e = element; e != null; e = e.parent)
                if (e == Root)
                    return true;

            return false;
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();

            _done.SubscribeCallback<ClickEvent>(OnDoneClicked).AddTo(_disposables);
            _cancel.SubscribeCallback<ClickEvent>(OnCancelClicked).AddTo(_disposables);
            _sign.SubscribeCallback<ClickEvent>(OnSignClicked).AddTo(_disposables);
            _stepDown.SubscribeCallback<ClickEvent>(OnStepDownClicked).AddTo(_disposables);
            _stepUp.SubscribeCallback<ClickEvent>(OnStepUpClicked).AddTo(_disposables);
            _previous.SubscribeCallback<ClickEvent>(OnPreviousClicked).AddTo(_disposables);
            _next.SubscribeCallback<ClickEvent>(OnNextClicked).AddTo(_disposables);

            _value.SubscribeCallbackValue(OnValueChanged).AddTo(_disposables);
            _value.RegisterCallback<FocusInEvent>(OnValueFocusIn);
            _value.RegisterCallback<FocusOutEvent>(OnValueFocusOut);
            Root.RegisterCallback<PointerDownEvent>(OnRootPointerDown, TrickleDown.TrickleDown);
            _disposables.Add(Disposable.Create(() =>
            {
                _value.UnregisterCallback<FocusInEvent>(OnValueFocusIn);
                _value.UnregisterCallback<FocusOutEvent>(OnValueFocusOut);
                Root.UnregisterCallback<PointerDownEvent>(OnRootPointerDown, TrickleDown.TrickleDown);
            }));

            // A press on the dim area is a Cancel rather than a Done: the author reached past the bar
            // to the level behind it, which is not a commit.
            Root.SubscribeBackdropClose(Revert).AddTo(_disposables);

            RefreshCaptions();
            _text.LanguageChanged.Subscribe(_ => RefreshCaptions()).AddTo(_disposables);
        }

        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _cancelDisposable?.Dispose();
            _disposables.Dispose();
        }

        protected override void ShowImpl()
        {
            base.ShowImpl();
            _cancelDisposable = _keybindings.SubscribeCancelWindow(Revert);
        }

        protected override void HideImpl()
        {
            base.HideImpl();
            _cancelDisposable?.Dispose();
            _cancelDisposable = null;

            IsOpen = false;
            _target = null;
            _targets = Array.Empty<IFieldInputTarget>();

            _focusRequest?.Pause();
            BlurValue();

            // Emptied on the way out, for the reason LevelPassphraseView empties its own: what was
            // typed has already been handed over, and one of the fields this bar edits is a
            // passphrase. Without notifying, since nothing is being written back here.
            _writing = true;
            _value.SetValueWithoutNotify(string.Empty);
            _writing = false;
        }

        /// <summary> Opens the bar on one field. <paramref name="targets"/> is the row it belongs to,
        /// so the navigation buttons can walk X to Y to Z without closing. </summary>
        public void Open(IReadOnlyList<IFieldInputTarget> targets, int index)
        {
            if (targets == null || targets.Count == 0) return;

            _targets = targets;
            _index = Mathf.Clamp(index, 0, targets.Count - 1);

            Bind(_targets[_index]);

            IsOpen = true;
            Show();

            // Focusing the field is what raises the system keyboard - this view is the only place in
            // the game where a field is deliberately given focus on a phone.
            RequestFocus();
        }

        // Paused by hand rather than through Until(): an item Until() has stopped still reads as
        // active, so a later Resume() would be a no-op and the second open would never focus.
        private void RequestFocus()
        {
            if (_focusRequest == null)
                _focusRequest = _value.schedule.Execute(TryFocus).Every(0);
            else
                _focusRequest.Resume();

            TryFocus();
        }

        private void TryFocus()
        {
            if (IsOpen && !_hasFocus)
            {
                _value.Focus();
                if (_hasFocus) _value.textSelection.SelectAll();
            }

            if (!IsOpen || _hasFocus) _focusRequest?.Pause();
        }

        private void BlurValue()
        {
            if (!_hasFocus) return;

            _selfBlur = true;
            _value.Blur();
            _selfBlur = false;
        }

        private void OnValueFocusIn(FocusInEvent evt) => _hasFocus = true;

        private void OnValueFocusOut(FocusOutEvent evt)
        {
            _hasFocus = false;
            if (!IsOpen || _selfBlur) return;

            // A press on the bar blurs the field too, since a runtime panel moves focus on every
            // pointer-down. That press is answered by what it landed on - Done, Cancel, the backdrop,
            // or a button that hands focus straight back - never by this.
            if (_pressFrame == Time.frameCount) return;

            Commit();
            Hide();
        }

        private void OnRootPointerDown(PointerDownEvent evt) => _pressFrame = Time.frameCount;

        private void Bind(IFieldInputTarget target)
        {
            _target = target;
            _original = target.Read();

            _title.text = target.Title;

            _writing = true;
            _value.SetValueWithoutNotify(_original);
            _writing = false;

            var edition = _value.textEdition;
            edition.keyboardType = FieldInputKeyboard.Resolve(target.Kind);
            edition.autoCorrection = false;

            // Written on EVERY bind, never only when it is true: the window is one element reused by
            // every field in the game, and a masked one left masked would hide the next field's
            // value with no way to see it.
            _value.isPasswordField = target.Masked;

            var numeric = FieldInputKeyboard.NeedsSignButton(target.Kind);
            _sign.style.display = numeric ? DisplayStyle.Flex : DisplayStyle.None;
            _stepDown.style.display = numeric ? DisplayStyle.Flex : DisplayStyle.None;
            _stepUp.style.display = numeric ? DisplayStyle.Flex : DisplayStyle.None;

            _previous.SetEnabled(_index > 0);
            _next.SetEnabled(_index < _targets.Count - 1);
        }

        private void RefreshCaptions()
        {
            _done.text = _text.Get(DoneKey);
            _cancel.text = _text.Get(CancelKey);
        }

        // A field that does not carry isDelayed is written as the author types, so whatever reads it -
        // a search list, a command palette - filters live. A delayed one waits for Done.
        private void OnValueChanged(ChangeEvent<string> evt)
        {
            if (_writing || _target == null) return;

            var text = FieldInputNumbers.Sanitize(evt.newValue, _target.Kind);
            if (text != evt.newValue)
            {
                _writing = true;
                _value.SetValueWithoutNotify(text);
                _writing = false;
            }

            if (_target.Delayed) return;

            _target.TryWrite(text);
        }

        private void Commit()
        {
            // A text that does not parse leaves the field alone rather than writing a zero into it.
            _target?.TryWrite(_value.value);
        }

        private void Revert()
        {
            // Only a live field needs undoing - a delayed one was never written to.
            if (_target is { Delayed: false }) _target.TryWrite(_original);

            Hide();
        }

        private void OnDoneClicked(ClickEvent evt)
        {
            Commit();
            Hide();
        }

        private void OnCancelClicked(ClickEvent evt) => Revert();

        private void OnSignClicked(ClickEvent evt)
        {
            if (_target == null) return;
            if (FieldInputNumbers.TryNegate(_value.value, _target.Kind, out var flipped)) SetText(flipped);

            RequestFocus();
        }

        private void OnStepDownClicked(ClickEvent evt) => Step(-1);

        private void OnStepUpClicked(ClickEvent evt) => Step(1);

        private void Step(int direction)
        {
            if (_target == null) return;
            if (FieldInputNumbers.TryStep(_value.value, _target.Kind, direction, out var stepped)) SetText(stepped);

            RequestFocus();
        }

        // Stepping and sign-flipping are the author editing, so a live field follows them - but they
        // are not TYPING, so the write is made here rather than through the value callback.
        private void SetText(string text)
        {
            _writing = true;
            _value.SetValueWithoutNotify(text);
            _writing = false;

            if (_target is { Delayed: false }) _target.TryWrite(text);
        }

        private void OnPreviousClicked(ClickEvent evt) => Move(-1);

        private void OnNextClicked(ClickEvent evt) => Move(1);

        // Moving to the next field COMMITS the current one: the author pressed an arrow, not Cancel.
        private void Move(int direction)
        {
            var next = _index + direction;
            if (next < 0 || next >= _targets.Count) return;

            Commit();

            // Blurred and focused again rather than left focused: the keyboard keeps the text and the
            // layout it was OPENED with, so the next field would otherwise be typed on the previous
            // field's keyboard - letters into a number - and its poll would copy the old text back in.
            BlurValue();

            _index = next;
            Bind(_targets[_index]);

            RequestFocus();
        }
    }
}
