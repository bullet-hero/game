using System;
using System.Threading;
using BH.Shared.Extensions;
using BH.Shared.Localization;
using Cysharp.Threading.Tasks;
using SimpleUITK;
using UniRx;
using UnityEngine.UIElements;
using VContainer.Unity;

namespace BH.Services.Shared.ViewsUnmanaged
{
    // ANDROID'S STORAGE ACCESS FRAMEWORK HAS NO RUNTIME PERMISSION, and this window is the whole of
    // what the game can honestly do about that. On Android 11+ there is nothing to request: the
    // system folder picker IS the consent, and a grant only exists for the folder the player pointed
    // at. So the game explains what is about to be asked for, once, and then opens the picker.
    //
    // IT IS NOT `DangerousActionView`, and the difference is not cosmetic: that one is titled
    // "Dangerous Action" and confirms with a red button, which is exactly the wrong thing to say
    // about a folder the player is choosing to share. Nothing here is destroyed or overwritten.
    //
    // IT ASKS ONCE, and the flag is the CALLER's (`FileSystemService`) rather than this view's - a
    // view that remembered whether it had been shown would be persistence in a UI class, and the
    // question "has this player been told" belongs beside the thing doing the telling.
    //
    // `AskAsync` rather than `Open(callback)`, the shape `LevelDeleteView` and `UnsavedChangesView`
    // already use: every caller holds something across the answer (which picker to open, with which
    // filter), and a callback would make each of them thread that through a closure.

    /// <summary> Explains what a folder grant is, before the system picker asks for one. </summary>
    public class StorageConsentView : View, IInitializable
    {
        private const string TitleKey = "root_storage-consent_title";
        private const string MessageKey = "root_storage-consent_message";
        private const string ConfirmKey = "root_storage-consent_confirm";
        private const string CancelKey = "root_storage-consent_cancel";

        private readonly ILocalizedText _text;

        private readonly Label _title;
        private readonly Label _message;
        private readonly Button _confirm;
        private readonly Button _cancel;
        private readonly Button _close;

        private readonly KeybindingsService _keybindings;
        private IDisposable _cancelDisposable;

        private readonly CompositeDisposable _disposables = new(5);

        private UniTaskCompletionSource<bool> _pending;

        public StorageConsentView(ILocalizedText text, VisualElement root,
            KeybindingsService keybindings) : base(root)
        {
            _keybindings = keybindings;
            _text = text;

            _title = Root.Q<Label>("storage-consent-title");
            _message = Root.Q<Label>("storage-consent-message");
            _confirm = Root.Q<Button>("storage-consent-confirm");
            _cancel = Root.Q<Button>("storage-consent-cancel");
            _close = Root.Q<Button>("close");
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();

            RefreshLabels();

            _confirm.SubscribeCallback<ClickEvent>(_ => Answer(true)).AddTo(_disposables);
            _cancel.SubscribeCallback<ClickEvent>(_ => Answer(false)).AddTo(_disposables);
            _close.SubscribeCallback<ClickEvent>(_ => Answer(false)).AddTo(_disposables);
            Root.SubscribeBackdropClose(() => Answer(false)).AddTo(_disposables);

            _text.LanguageChanged.Subscribe(_ => RefreshLabels()).AddTo(_disposables);

            Hide();
        }

        // Escape answers exactly as the backdrop does, subscribed while shown and dropped when
        // hidden - see KeybindingsService.SubscribeCancelWindow.
        protected override void ShowImpl()
        {
            base.ShowImpl();
            _cancelDisposable = _keybindings?.SubscribeCancelWindow(() => Answer(false));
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
            Answer(false);
            _disposables.Dispose();
        }

        /// <summary> Shows the explanation and waits. False means the player backed out, in which
        /// case no picker should open at all. </summary>
        // A question already up is answered as a Cancel first: two overlapping asks would leave the
        // first one's awaiter parked forever, and two buttons can be pressed in one frame.
        public async UniTask<bool> AskAsync(CancellationToken token = default)
        {
            Answer(false);

            RefreshLabels();
            Show();
            _pending = new UniTaskCompletionSource<bool>();

            using (token.Register(() => Answer(false)))
                return await _pending.Task;
        }

        private void RefreshLabels()
        {
            _title.text = _text.Get(TitleKey);
            _message.text = _text.Get(MessageKey);
            _confirm.text = _text.Get(ConfirmKey);
            _cancel.text = _text.Get(CancelKey);
        }

        private void Answer(bool confirmed)
        {
            var pending = _pending;
            if (pending == null) return;

            _pending = null;
            Hide();
            pending.TrySetResult(confirmed);
        }
    }
}