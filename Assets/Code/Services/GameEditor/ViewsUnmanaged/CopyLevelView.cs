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
    /// <summary> What the author chose when they picked a level the editor cannot open. </summary>
    public enum CopyLevelAnswer
    {
        /// <summary>Do nothing - no copy is made and the editor stays where it was.</summary>
        Cancel,

        /// <summary>Make the copy and leave the editor where it was.</summary>
        Copy,

        /// <summary>Make the copy and open it.</summary>
        CopyAndOpen,
    }

    // A LEVEL THE GAME SHIPS CANNOT BE EDITED, and this is what the editor offers instead of a
    // refusal. Nothing here is destructive - the original is read, never touched - so none of the
    // three answers is the red one, unlike its neighbour UnsavedChangesView.
    //
    // COPY-AND-OPEN IS THE PRIMARY ANSWER and is listed first: somebody who reached for a builtin
    // level in the EDITOR wanted to edit it. Copy-only exists for the other case, filling a library
    // without leaving the level currently open.
    //
    // Every label is filled from here rather than bound in the .uxml, hence `runtime-text` on all of
    // them: the title names the level, so it cannot be a static binding.
    //
    // Its markup deliberately carries NO inline offsets, unlike `unsaved-changes` beside it - see
    // EditorSettingsStyle.uss for why a percent inset is one aspect ratio's layout.

    /// <summary> Offers to copy a level that cannot be opened for editing. </summary>
    public class CopyLevelView : View
    {
        private const string TitleKey = "editor_copy-level_title";
        private const string CopyOpenKey = "editor_copy-level_copy-open";
        private const string CopyKey = "editor_copy-level_copy";
        private const string CancelKey = "editor_copy-level_cancel";

        private readonly ILocalizedText _text;

        private readonly Label _title;
        private readonly Button _copyOpen;
        private readonly Button _copy;
        private readonly Button _cancel;

        private readonly KeybindingsService _keybindings;
        private IDisposable _cancelDisposable;

        private readonly CompositeDisposable _disposables = new(4);

        private UniTaskCompletionSource<CopyLevelAnswer> _pending;

        public CopyLevelView(ILocalizedText text, VisualElement root,
            KeybindingsService keybindings) : base(root)
        {
            _keybindings = keybindings;
            _text = text;

            _title = root.Q<Label>("copy-level-title");
            _copyOpen = root.Q<Button>("copy-level-copy-open");
            _copy = root.Q<Button>("copy-level-copy");
            _cancel = root.Q<Button>("copy-level-cancel");
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();

            _copyOpen.text = _text.Get(CopyOpenKey);
            _copy.text = _text.Get(CopyKey);
            _cancel.text = _text.Get(CancelKey);

            _copyOpen.SubscribeCallback<ClickEvent>(_ => Answer(CopyLevelAnswer.CopyAndOpen)).AddTo(_disposables);
            _copy.SubscribeCallback<ClickEvent>(_ => Answer(CopyLevelAnswer.Copy)).AddTo(_disposables);
            _cancel.SubscribeCallback<ClickEvent>(_ => Answer(CopyLevelAnswer.Cancel)).AddTo(_disposables);

            // A press on the dim behind the window is a Cancel, like every other modal here.
            Root.SubscribeBackdropClose(() => Answer(CopyLevelAnswer.Cancel)).AddTo(_disposables);

            _text.LanguageChanged.Subscribe(_ => RefreshButtons()).AddTo(_disposables);

            Hide();
        }

        // Escape closes it, subscribed while shown and dropped when hidden - the shape every
        // modal in this project uses, see KeybindingsService.SubscribeCancelWindow.
        protected override void ShowImpl()
        {
            base.ShowImpl();
            _cancelDisposable = _keybindings.SubscribeCancelWindow(() => Answer(CopyLevelAnswer.Cancel));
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
            Answer(CopyLevelAnswer.Cancel);
            _disposables.Dispose();
        }

        private void RefreshButtons()
        {
            _copyOpen.text = _text.Get(CopyOpenKey);
            _copy.text = _text.Get(CopyKey);
            _cancel.text = _text.Get(CancelKey);
        }

        // A question already up is answered as a Cancel first: two overlapping asks would leave the
        // first one's awaiter parked forever, and a level browser can produce two clicks.

        /// <summary> Shows the question and waits for one of the three answers. </summary>
        public async UniTask<CopyLevelAnswer> AskAsync(string levelName, CancellationToken token)
        {
            Answer(CopyLevelAnswer.Cancel);

            // string.Format rather than the table's own substitution: an entry created by a CSV
            // import carries IsSmart = false, so its {0} would reach the screen as literal braces.
            _title.text = _text.Get(TitleKey, levelName);

            Show();
            _pending = new UniTaskCompletionSource<CopyLevelAnswer>();

            using (token.Register(() => Answer(CopyLevelAnswer.Cancel)))
                return await _pending.Task;
        }

        private void Answer(CopyLevelAnswer answer)
        {
            var pending = _pending;
            if (pending == null) return;

            _pending = null;
            Hide();
            pending.TrySetResult(answer);
        }
    }
}