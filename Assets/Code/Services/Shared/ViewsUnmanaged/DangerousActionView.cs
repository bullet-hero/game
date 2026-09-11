using System;
using System.Threading;
using BH.Shared.Extensions;
using Cysharp.Threading.Tasks;
using SimpleUITK;
using UniRx;
using UnityEngine.UIElements;
using VContainer.Unity;
using BH.Services.Shared.Audio;

namespace BH.Services.Shared.ViewsUnmanaged
{
    // Same Open(payload, callback) / confirm-once / cancel-does-nothing shape as the contextual
    // pickers (see Inspector/Contextual), just with a sentence instead of a grid: the caller decides
    // WHAT is dangerous and how to say it, this only makes the author say yes to it. Generic on
    // purpose - it holds no reference to generators or anything else that opens it, so the next
    // irreversible-looking action reuses it instead of growing its own modal.
    //
    // Not a replacement for refusing an action: a run that cannot legally happen is stopped with a
    // reason (GeneratorsView's CanRun), while this is for a run that is legal, wanted, and simply
    // reaches further than the author was looking.

    /// <summary> Modal "are you sure" for an action that destroys or rewrites existing content. </summary>
    // IInitializable rather than an AddChild, for ContextMenuView's reason: it lives in the panel's
    // overlay-host now and belongs to no screen, so nothing adopts it and InitializeImpl would never
    // run - which leaves every button here inert, close included.
    public class DangerousActionView : View, IInitializable
    {
        private readonly Label _message;
        private readonly Button _confirm;
        private readonly Button _cancel;
        private readonly Button _close;

        private readonly CompositeDisposable _disposables = new(4);
        private Action _onConfirmed;
        private UniTaskCompletionSource<bool> _pending;

        private readonly AppAudioService _audio;
        private readonly KeybindingsService _keybindings;

        private IDisposable _cancelDisposable;

        public DangerousActionView(VisualElement root, AppAudioService audio,
            KeybindingsService keybindings) : base(root)
        {
            _audio = audio;
            _keybindings = keybindings;
            _message = Root.Q<Label>("dangerous-action-message");
            _confirm = Root.Q<Button>("dangerous-action-confirm");
            _cancel = Root.Q<Button>("cancel");
            _close = Root.Q<Button>("close");
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            _confirm.SubscribeCallback<ClickEvent>(OnConfirmClicked).AddTo(_disposables);
            _cancel.SubscribeCallback<ClickEvent>(OnCancelClicked).AddTo(_disposables);
            _close.SubscribeCallback<ClickEvent>(OnCancelClicked).AddTo(_disposables);
            Root.SubscribeBackdropClose(Hide).AddTo(_disposables);
        }

        // Cleared rather than disposed, for the reason ContextMenuView's own DisposeImpl states: a
        // disposed composite swallows every later subscription, so a re-initialize has to work.
        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _disposables.Clear();
        }

        // BACK IS A CANCEL HERE, and it takes the exclusive subscription rather than the observing
        // one: without it the press walked past this window to the screen underneath, which then
        // closed itself while the question was still on top of it.
        protected override void ShowImpl()
        {
            base.ShowImpl();
            _cancelDisposable = _keybindings?.SubscribeCancelWindow(Hide);
        }

        protected override void HideImpl()
        {
            base.HideImpl();

            _cancelDisposable?.Dispose();
            _cancelDisposable = null;

            _onConfirmed = null;
            _message.text = string.Empty;

            // A window that closes any other way - Cancel, the close button, the backdrop, Back -
            // is a NO, and an awaiting caller has to be told so rather than left holding a task that
            // never completes. TrySet, because the confirm path has already answered by the time it
            // reaches here.
            var pending = _pending;
            _pending = null;
            pending?.TrySetResult(false);
        }

        /// <summary> Opens the confirmation, invoking onConfirmed exactly once if the author accepts,
        /// and never if they cancel or close it. </summary>
        public void Open(string message, Action onConfirmed)
        {
            // A MODAL ANNOUNCES ITSELF, and it is the one interface sound with no press behind it.
            // Everything else here answers something the author just did; this answers the screen
            // changing under them, which on a covered screen is the whole of what happened.
            _audio.PlayUi(UiSound.Open);
            _message.text = message;
            _onConfirmed = onConfirmed;
            Show();
        }

        // THE AWAITABLE HALF, for a caller that has to hold something across the answer - the same
        // shape CopyLevelView and UnsavedChangesView already take. Open(message, callback) stays for
        // the callers that just fire an action and forget; this one is for the ones that cannot.

        /// <summary> Opens the confirmation and answers what the author chose. </summary>
        public UniTask<bool> AskAsync(string message, CancellationToken token = default)
        {
            _pending = new UniTaskCompletionSource<bool>();
            Open(message, null);

            return _pending.Task.AttachExternalCancellation(token)
                .SuppressCancellationThrow()
                .ContinueWith(result => !result.IsCanceled && result.Result);
        }

        private void OnCancelClicked(ClickEvent evt) => Hide();

        // Hide first, then invoke: the callback usually opens or closes something of its own, and it
        // must not have to work around this modal still being up - same ordering as every picker's
        // Pick().
        private void OnConfirmClicked(ClickEvent evt)
        {
            var callback = _onConfirmed;
            var pending = _pending;
            _pending = null;

            Hide();

            pending?.TrySetResult(true);
            callback?.Invoke();
        }
    }
}