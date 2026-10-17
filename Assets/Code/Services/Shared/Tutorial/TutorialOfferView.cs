using System;
using System.Threading;
using BH.Shared.Extensions;
using BH.Shared.Localization;
using Cysharp.Threading.Tasks;
using SimpleUITK;
using UniRx;
using UnityEngine.UIElements;
using VContainer.Unity;

namespace BH.Services.Shared.Tutorial
{
    // Asked once, and the flag is the CALLER's (MenuEntryPoint), as with StorageConsentView. Only a BUTTON
    // answers: a No is persisted for good, so the backdrop has no close handler and Back is claimed as the
    // topmost window and swallowed. `AskAsync`, the shape StorageConsentView uses.

    /// <summary> Offers the tutorial on a first launch. </summary>
    public class TutorialOfferView : View, IInitializable
    {
        private const string TitleKey = "menu_tutorial-offer_title";
        private const string MessageKey = "menu_tutorial-offer_message";
        private const string ConfirmKey = "menu_tutorial-offer_confirm";
        private const string CancelKey = "menu_tutorial-offer_cancel";

        private readonly ILocalizedText _text;
        private readonly KeybindingsService _keybindings;

        private readonly Label _title;
        private readonly Label _message;
        private readonly Button _confirm;
        private readonly Button _cancel;
        private readonly Button _close;

        private readonly CompositeDisposable _disposables = new(5);
        private IDisposable _cancelDisposable;
        private UniTaskCompletionSource<bool> _pending;

        public TutorialOfferView(ILocalizedText text, VisualElement root, KeybindingsService keybindings)
            : base(root)
        {
            _text = text;
            _keybindings = keybindings;

            _title = Root.Q<Label>("tutorial-offer-title");
            _message = Root.Q<Label>("tutorial-offer-message");
            _confirm = Root.Q<Button>("tutorial-offer-confirm");
            _cancel = Root.Q<Button>("tutorial-offer-cancel");
            _close = Root.Q<Button>("close");
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();

            RefreshLabels();

            _confirm.SubscribeCallback<ClickEvent>(_ => Answer(true)).AddTo(_disposables);
            _cancel.SubscribeCallback<ClickEvent>(_ => Answer(false)).AddTo(_disposables);
            _close.SubscribeCallback<ClickEvent>(_ => Answer(false)).AddTo(_disposables);

            _text.LanguageChanged.Subscribe(_ => RefreshLabels()).AddTo(_disposables);

            Hide();
        }

        protected override void ShowImpl()
        {
            base.ShowImpl();
            _cancelDisposable = _keybindings?.SubscribeCancelWindow(static () => { }); // swallowed, see header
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
            Answer(false);
            _disposables.Dispose();
        }

        /// <summary> Shows the offer and waits. True means "start the tutorial". </summary>
        // A question already up is answered as a decline first - two overlapping asks would leave the
        // first one's awaiter parked forever.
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