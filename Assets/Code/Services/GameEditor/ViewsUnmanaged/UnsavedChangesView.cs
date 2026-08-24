using System.Threading;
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
        /// <summary>Do nothing - neither save nor replace the level.</summary>
        Cancel,

        /// <summary>Save the open level, and do NOT go on to open or create anything.</summary>
        Save,

        /// <summary>Throw the edits away and go on.</summary>
        Discard,
    }

    // THE ONLY QUESTION IN THE EDITOR THAT CAN LOSE WORK, so it is the only modal here with three
    // answers rather than two. Save is NOT "save and then continue": it saves and stops, because an
    // author who reaches for it is answering "I did not mean to leave this yet", and a flow that then
    // opened another level anyway would have taken the second decision for them. The one press that
    // does replace the level is the red one, and it says what it costs.
    //
    // It is ONE view over one element rather than one per screen, unlike the LevelPassphraseView it
    // is otherwise shaped after: both askers - the level browser and the create-level screen - live
    // inside `editor-settings-screen` and in this one assembly, so a second copy would be two modals
    // that can disagree rather than two screens that cannot see each other.
    //
    // Every label is filled from here rather than bound in the `.uxml`, which is why they all carry
    // `runtime-text`: the three answers have to read as one sentence with the title, and a binding
    // would fix them one entry at a time in a file that cannot see the other three.

    /// <summary> Asks whether the open level's unsaved edits may be lost. </summary>
    public class UnsavedChangesView : View
    {
        private const string TitleKey = "editor_unsaved-changes_title";
        private const string SaveKey = "editor_unsaved-changes_save";
        private const string DiscardKey = "editor_unsaved-changes_discard";
        private const string CancelKey = "editor_unsaved-changes_cancel";

        private readonly LocalizedBinder _binder;

        private readonly Label _title;
        private readonly Button _save;
        private readonly Button _discard;
        private readonly Button _cancel;

        private readonly CompositeDisposable _disposables = new(4);

        private UniTaskCompletionSource<UnsavedChangesAnswer> _pending;

        public UnsavedChangesView(LocalizedBinder binder, VisualElement root) : base(root)
        {
            _binder = binder;

            _title = root.Q<Label>("unsaved-changes-title");
            _save = root.Q<Button>("unsaved-changes-save");
            _discard = root.Q<Button>("unsaved-changes-discard");
            _cancel = root.Q<Button>("unsaved-changes-cancel");
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();

            _binder.BindText(_title, TitleKey);
            _binder.BindText(_save, SaveKey);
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

        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            Answer(UnsavedChangesAnswer.Cancel);
            _disposables.Dispose();
        }

        // A question already up is answered as a Cancel first: two overlapping asks would leave the
        // first one's awaiter parked forever, and a level browser can produce two clicks.

        /// <summary> Shows the question and waits for one of the three answers. </summary>
        public async UniTask<UnsavedChangesAnswer> AskAsync(CancellationToken token)
        {
            Answer(UnsavedChangesAnswer.Cancel);

            Show();
            _pending = new UniTaskCompletionSource<UnsavedChangesAnswer>();

            using (token.Register(() => Answer(UnsavedChangesAnswer.Cancel)))
                return await _pending.Task;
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
