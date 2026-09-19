using System;
using BH.Services.Shared;
using BH.Services.Shared.Keybindings;
using BH.Services.Shared.Utils;
using BH.Shared.Extensions;
using BH.Shared.Localization;
using SimpleUITK;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.ViewsUnmanaged
{
    // DELETING A RESOURCE SOMETHING STILL POINTS AT IS THE ONE DELETE HERE THAT SAID NOTHING. The
    // row's x removed the texture, the objects drawing with it kept a reference resolving to
    // nothing, and what that cost was discovered on the next load - by which point the level had
    // been edited further and the undo that would have fixed it was long gone. The count comes from
    // the SDK's ResourceReferenceUtils; this is only the question.
    //
    // ASKED ONLY WHEN THE ANSWER IS NOT ZERO. A resource nothing references is deleted straight
    // through, because a confirmation that always appears is one an author learns to dismiss without
    // reading - and then the one that mattered is dismissed too.
    //
    // IT IS NOT DangerousActionView, and that is a constraint rather than a choice: the app-wide one
    // lives in EditorScreen.uxml, which the Level Settings screen COVERS, so it opens behind this
    // screen and cannot be reached. LevelBackupsView's own confirmation records the same thing and
    // is the shape this copies - a sibling element declared after the content in
    // LevelSettingsScreen.uxml, sibling order being draw order.
    //
    // ONE INSTANCE FOR EVERY RESOURCE TAB rather than one per tab: they ask the same question about
    // different things, and a modal per tab is seven copies of this markup to keep in step.

    /// <summary> The question in front of deleting a resource the level still references. </summary>
    public class ResourceDeleteConfirmView : View
    {
        private readonly KeybindingsService _keybindings;
        private readonly ILocalizedText _text;

        private readonly Label _message;
        private readonly Button _confirm;
        private readonly Button _cancel;
        private readonly Button _close;

        private readonly CompositeDisposable _disposables = new(4);

        private IDisposable _cancelDisposable;
        private Action _onConfirmed;

        public ResourceDeleteConfirmView(KeybindingsService keybindings, ILocalizedText text,
            VisualElement root) : base(root)
        {
            _keybindings = keybindings;
            _text = text;

            _message = Root.Q<Label>("resource-delete-message");
            _confirm = Root.Q<Button>("resource-delete-confirm");
            _cancel = Root.Q<Button>("resource-delete-cancel");
            _close = Root.Q<Button>("resource-delete-close");
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();

            _confirm.SubscribeCallback<ClickEvent>(_ => OnConfirmClicked()).AddTo(_disposables);
            _cancel.SubscribeCallback<ClickEvent>(_ => Hide()).AddTo(_disposables);
            _close.SubscribeCallback<ClickEvent>(_ => Hide()).AddTo(_disposables);
            Root.SubscribeBackdropClose(Hide).AddTo(_disposables);
        }

        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _cancelDisposable?.Dispose();
            _disposables.Dispose();
        }

        // THE CALLER DECIDES WHETHER TO ASK AT ALL, which is what keeps this from being a
        // confirmation on every delete: a resource nothing points at goes straight through, and this
        // is only reached once a count came back above zero.

        /// <summary> Ask before deleting something <paramref name="referenceCount"/> things point
        /// at, and run <paramref name="onConfirmed"/> if the author says yes. </summary>
        public void Ask(int referenceCount, Action onConfirmed)
        {
            _onConfirmed = onConfirmed;
            _message.text = _text.Get("editor_resource-delete_body", referenceCount);
            Show();
        }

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

            // Dropped on the way out whichever way it closed, so a cancelled question cannot be
            // answered later by a stray press on a re-shown window.
            _onConfirmed = null;
        }

        // A window that stays closed for most of a session, and nothing in it lives on the
        // scheduler - the two conditions Docs/Plans/UI_PANEL_COST_PLAN.md sets for this.
        protected override bool DetachWhenHidden => true;

        private void OnConfirmClicked()
        {
            var action = _onConfirmed;
            Hide();
            action?.Invoke();
        }
    }
}
