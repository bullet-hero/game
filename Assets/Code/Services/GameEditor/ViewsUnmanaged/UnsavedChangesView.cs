using System;
using System.Threading;
using BH.Services.Shared;
using BH.Shared.Extensions;
using BH.Shared.Localization;
using Cysharp.Threading.Tasks;
using SimpleUITK;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.ViewsUnmanaged
{
    /// <summary> What the author chose when told the open level has unsaved edits. </summary>
    public enum UnsavedChangesAnswer
    {
        /// <summary>Do nothing - neither save nor carry on.</summary>
        Cancel,

        /// <summary>Save the open level, then carry on with what was asked.</summary>
        Save,

        /// <summary>Throw the edits away and go on.</summary>
        Discard,
    }

    // Which answers an operation may offer is its own property, named at the call site: anything that
    // replaces or leaves the level may throw the edits away, Play may not (the trip back from Game re-reads
    // FROM DISK, so Discard would take the work at the return).

    /// <summary> Which question is being asked, hence which answers are on offer. </summary>
    public enum UnsavedChangesKind
    {
        /// <summary>The level is about to be replaced or left. All three answers.</summary>
        Replace,

        /// <summary>The level is about to be played from the editor. Save or Cancel, no Discard.</summary>
        Play,
    }

    // The only question that can lose work, so the only three-answer modal. Save means save and CARRY ON. One
    // view over one element in EditorRoot.uxml: seven operations cannot drift apart, and a modal in a sibling
    // screen opens UNDERNEATH. Labels are `runtime-text`.

    /// <summary> Asks whether the open level's unsaved edits may be lost. </summary>
    public class UnsavedChangesView : View
    {
        private const string TitleKey = "editor_unsaved-changes_title";
        private const string TitlePlayKey = "editor_unsaved-changes_title-play";
        private const string SaveKey = "editor_unsaved-changes_save";
        private const string SavePlayKey = "editor_unsaved-changes_save-play";
        private const string DiscardKey = "editor_unsaved-changes_discard";
        private const string CancelKey = "editor_unsaved-changes_cancel";

        private readonly LocalizedBinder _binder;

        private readonly Label _title;
        private readonly Button _save;
        private readonly Button _discard;
        private readonly Button _cancel;

        // NULLABLE, like the other hand-built modals in the project: this view is constructed
        // directly in its own tests, where there is no container to resolve a service out of.
        private readonly KeybindingsService _keybindings;
        private IDisposable _cancelDisposable;

        private readonly CompositeDisposable _disposables = new(4);

        private UniTaskCompletionSource<UnsavedChangesAnswer> _pending;

        public UnsavedChangesView(LocalizedBinder binder, VisualElement root,
            KeybindingsService keybindings = null) : base(root)
        {
            _keybindings = keybindings;
            _binder = binder;

            _title = root.Q<Label>("unsaved-changes-title");
            _save = root.Q<Button>("unsaved-changes-save");
            _discard = root.Q<Button>("unsaved-changes-discard");
            _cancel = root.Q<Button>("unsaved-changes-cancel");
        }

        // Declared last in EditorRoot.uxml so it covers all three screens, and pinned to the front so
        // showing a screen underneath it cannot take that away - see ViewStackOrder.
        protected override ViewStackOrder StackOrderOnShow => ViewStackOrder.Front;

        protected override void InitializeImpl()
        {
            base.InitializeImpl();

            // Only the two labels that never change with the kind are bound here; the title and the
            // Save button are rebound per ask, in Apply.
            _binder.BindText(_discard, DiscardKey);
            _binder.BindText(_cancel, CancelKey);

            _save.SubscribeCallback<ClickEvent>(_ => Answer(UnsavedChangesAnswer.Save)).AddTo(_disposables);
            _discard.SubscribeCallback<ClickEvent>(_ => Answer(UnsavedChangesAnswer.Discard)).AddTo(_disposables);
            _cancel.SubscribeCallback<ClickEvent>(_ => Answer(UnsavedChangesAnswer.Cancel)).AddTo(_disposables);

            // A press on the dim behind the window is a Cancel, like every other modal here - the one
            // answer that changes nothing is also the one a stray press may safely mean.
            Root.SubscribeBackdropClose(() => Answer(UnsavedChangesAnswer.Cancel)).AddTo(_disposables);

            Hide();
        }

        // Escape answers exactly as the backdrop does, subscribed while shown and dropped when
        // hidden - see KeybindingsService.SubscribeCancelWindow.
        protected override void ShowImpl()
        {
            base.ShowImpl();
            _cancelDisposable = _keybindings?.SubscribeCancelWindow(() => Answer(UnsavedChangesAnswer.Cancel));
        }

        // A window that stays closed for most of a session, and nothing in it lives on the
        // scheduler - the two conditions Docs/Plans/UI_PANEL_COST_PLAN_COMPLETED.md sets for this.
        protected override bool DetachWhenHidden => true;

        protected override void HideImpl()
        {
            base.HideImpl();
            _cancelDisposable?.Dispose();
            _cancelDisposable = null;
        }

        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _cancelDisposable?.Dispose();
            Answer(UnsavedChangesAnswer.Cancel);
            _disposables.Dispose();
        }

        // A question already up is answered as a Cancel first: two overlapping asks would leave the
        // first one's awaiter parked forever, and a level browser can produce two clicks.

        /// <summary> Shows the question and waits for one of the answers <paramref name="kind"/>
        /// offers. </summary>
        public async UniTask<UnsavedChangesAnswer> AskAsync(UnsavedChangesKind kind, CancellationToken token)
        {
            Answer(UnsavedChangesAnswer.Cancel);

            Apply(kind);

            Show();
            _pending = new UniTaskCompletionSource<UnsavedChangesAnswer>();

            using (token.Register(() => Answer(UnsavedChangesAnswer.Cancel)))
                return await _pending.Task;
        }

        // Rebound, not written, so the labels that change with the kind follow the language
        // (LocalizedBinder.Unbind). A hidden Discard is hidden, not disabled: Play simply has no such answer.
        private void Apply(UnsavedChangesKind kind)
        {
            var play = kind == UnsavedChangesKind.Play;

            _binder.Unbind(_title);
            _binder.Unbind(_save);
            _binder.BindText(_title, play ? TitlePlayKey : TitleKey);
            _binder.BindText(_save, play ? SavePlayKey : SaveKey);

            _discard.style.display = new StyleEnum<DisplayStyle>(
                play ? DisplayStyle.None : DisplayStyle.Flex);
        }

        private void Answer(UnsavedChangesAnswer answer)
        {
            var pending = _pending;
            if (pending == null) return;

            _pending = null;
            Hide();
            pending.TrySetResult(answer);
        }
    }
}