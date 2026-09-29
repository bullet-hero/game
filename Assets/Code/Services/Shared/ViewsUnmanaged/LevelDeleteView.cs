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
    /// <summary> What the player chose in the level-delete window. </summary>
    public readonly struct LevelDeleteAnswer
    {
        /// <summary>False for Cancel, for the close button and for a press on the backdrop.</summary>
        public readonly bool Confirmed;

        public readonly bool DeleteStatistics;
        public readonly bool DeleteBackups;

        public LevelDeleteAnswer(bool confirmed, bool deleteStatistics, bool deleteBackups)
        {
            Confirmed = confirmed;
            DeleteStatistics = deleteStatistics;
            DeleteBackups = deleteBackups;
        }

        public static readonly LevelDeleteAnswer Cancelled = new(false, false, false);
    }

    // A MODAL OF ITS OWN RATHER THAN DangerousActionView, and the two toggles are the whole reason:
    // that one answers yes or no, this one comes back with three facts. It takes the AskAsync shape
    // CopyLevelView and UnsavedChangesView already use, since a caller here has to hold the level it
    // is deleting across the answer anyway.
    //
    // IT IS ALSO THE ONLY DELETE WINDOW IN THE GAME. The editor's Dangerous Zone had a hand-rolled
    // one declared inside LevelSettingsScreen.uxml, which meant the level currently open was deleted
    // by a different question than every other level - and, being declared in one screen, it could
    // never be opened from another. This one lives in the panel's overlay-host, so both browsers and
    // the Dangerous Zone reach it.
    //
    // BOTH TOGGLES ARE CLEARED ON EVERY HIDE. Statistics and backups sit outside the level folder
    // exactly so they survive it; a window that remembered the last answer would eventually take
    // them without being asked again.

    /// <summary> Confirms deleting one level, and asks what else goes with it. </summary>
    public class LevelDeleteView : View, IInitializable
    {
        private const string TitleKey = "root_level-delete_title";
        private const string MessageKey = "root_level-delete_message";
        private const string WorkshopMessageKey = "root_level-delete_message-workshop";
        private const string StatisticsKey = "root_level-delete_statistics";
        private const string BackupsKey = "root_level-delete_backups";
        private const string ConfirmKey = "root_level-delete_confirm";
        private const string CancelKey = "root_level-delete_cancel";

        private readonly ILocalizedText _text;

        private readonly Label _title;
        private readonly Label _message;
        private readonly Toggle _statistics;
        private readonly Toggle _backups;
        private readonly Button _confirm;
        private readonly Button _cancel;
        private readonly Button _close;

        private readonly CompositeDisposable _disposables = new(6);

        private UniTaskCompletionSource<LevelDeleteAnswer> _pending;

        private readonly KeybindingsService _keybindings;

        private IDisposable _cancelDisposable;

        public LevelDeleteView(ILocalizedText text, KeybindingsService keybindings, VisualElement root)
            : base(root)
        {
            _text = text;
            _keybindings = keybindings;

            _title = Root.Q<Label>("level-delete-title");
            _message = Root.Q<Label>("level-delete-message");
            _statistics = Root.Q<Toggle>("level-delete-statistics");
            _backups = Root.Q<Toggle>("level-delete-backups");
            _confirm = Root.Q<Button>("level-delete-confirm");
            _cancel = Root.Q<Button>("level-delete-cancel");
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

        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            Answer(false);
            _disposables.Dispose();
        }

        // Back answers this question as a Cancel, and takes the exclusive subscription so the press
        // stops here rather than closing the browser that asked.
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

            _statistics.SetValueWithoutNotify(false);
            _backups.SetValueWithoutNotify(false);
        }

        // A question already up is answered as a Cancel first: two overlapping asks would leave the
        // first one's awaiter parked forever, and a level browser can produce two presses.

        /// <summary> Shows the window and waits for the answer. <paramref name="workshop"/> says the
        /// level is a Workshop subscription, which removing ends. </summary>
        public async UniTask<LevelDeleteAnswer> AskAsync(string levelName, CancellationToken token,
            bool workshop = false)
        {
            Answer(false);

            // Get(key, args), never string.Format(Get(key), ...): the entry is Smart, and resolving it
            // without its argument had already emptied the {0} - `Delete ""?`. Get(key, args) formats
            // a plain (CSV-imported) entry as well.
            _title.text = _text.Get(TitleKey);
            _message.text = _text.Get(workshop ? WorkshopMessageKey : MessageKey, levelName);

            Show();
            _pending = new UniTaskCompletionSource<LevelDeleteAnswer>();

            using (token.Register(() => Answer(false)))
                return await _pending.Task;
        }

        private void RefreshLabels()
        {
            _statistics.label = _text.Get(StatisticsKey);
            _backups.label = _text.Get(BackupsKey);
            _confirm.text = _text.Get(ConfirmKey);
            _cancel.text = _text.Get(CancelKey);
        }

        // The toggles are read BEFORE Hide clears them, which is why the answer is assembled here
        // rather than by whoever awaits it.
        private void Answer(bool confirmed)
        {
            var pending = _pending;
            if (pending == null) return;

            _pending = null;
            var answer = confirmed
                ? new LevelDeleteAnswer(true, _statistics.value, _backups.value)
                : LevelDeleteAnswer.Cancelled;

            Hide();
            pending.TrySetResult(answer);
        }
    }
}