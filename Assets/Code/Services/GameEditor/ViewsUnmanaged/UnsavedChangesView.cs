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

    // WHICH ANSWERS AN OPERATION MAY OFFER IS THE OPERATION'S OWN PROPERTY, not the modal's, so it
    // is named at the call site rather than inferred here. Only one distinction exists today and it
    // is a real one: everything that replaces or leaves the level can honestly throw the edits away,
    // while Play cannot, because the trip back from Game re-reads the level FROM DISK - a Discard
    // there would look like it worked and take the work at the return instead.

    /// <summary> Which question is being asked, hence which answers are on offer. </summary>
    public enum UnsavedChangesKind
    {
        /// <summary>The level is about to be replaced or left. All three answers.</summary>
        Replace,

        /// <summary>The level is about to be played from the editor. Save or Cancel, no Discard.</summary>
        Play,
    }

    // THE ONLY QUESTION IN THE EDITOR THAT CAN LOSE WORK, so it is the only modal here that offers
    // three answers. SAVE MEANS SAVE AND CARRY ON - it used to save and STOP, on the reasoning that
    // an author reaching for it is answering "not yet", and that reading does not survive contact
    // with the operations that actually ask: Play and Quit are the commonest two, and there "saved,
    // now press it again" is a second press for a decision already taken. Word, Visual Studio and
    // Photoshop all answer the same way. The one press that loses work is still the red one, and it
    // still says what it costs.
    //
    // It is ONE view over one element rather than one per screen, unlike the LevelPassphraseView it
    // is otherwise shaped after - so the seven operations that can lose work cannot drift apart in
    // what they ask. That is also why the element lives at the top of `EditorRoot.uxml` rather than
    // inside a screen: five of those seven are reached from `editor-screen` and from
    // `level-settings-screen`, and a modal declared inside a sibling screen opens UNDERNEATH the one
    // covering it - the same trap `LevelBackupsView` and `RawAddView` both record.
    //
    // Every label is filled from here rather than bound in the `.uxml`, which is why they all carry
    // `runtime-text`: the answers have to read as one sentence with the title, a binding would fix
    // them one entry at a time in a file that cannot see the others, and the title and the Save
    // button additionally change with the kind being asked.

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
        // scheduler - the two conditions Docs/Plans/UI_PANEL_COST_PLAN.md sets for this.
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

        // REBOUND RATHER THAN WRITTEN, so the two labels that change with the kind keep following the
        // language exactly as the two that do not. `Unbind` is what LocalizedBinder's own header
        // calls the case it exists for - an element whose key changes, rather than teardown.
        //
        // A hidden Discard is hidden rather than disabled: a greyed button is an answer the author is
        // meant to reach for and cannot, and there is no such answer here - Play simply has two.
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