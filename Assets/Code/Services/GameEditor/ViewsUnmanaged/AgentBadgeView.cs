using BH.Services.GameEditor.Agent;
using BH.Services.Shared.Agent;
using BH.Shared.Extensions;
using BH.Shared.Localization;
using SimpleUITK;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.ViewsUnmanaged
{
    // A write is over within its frame, so "working" is held for a moment after it ends to be readable.

    /// <summary> The AI presence badge, shown only while a client is connected: the word AI coloured by
    /// state (idle, working, last call failed) with the state in words as its tooltip, and a cross that
    /// stops the client. </summary>
    public class AgentBadgeView : View
    {
        // The same word in every language: the state is the colour, the words are the tooltip.
        private const string Word = "AI";
        private const string ConnectedKey = "editor_agent-badge_connected";
        private const string WorkingKey = "editor_agent-badge_working";
        private const string StopTooltipKey = "editor_agent-badge_stop-tooltip";
        private const string WorkingClass = "agent-badge--working";
        private const string FailedClass = "agent-badge--failed";
        private const long WorkingHoldMs = 1500;
        private const int MaxCaption = 48;
        private const int MaxFailure = 160;

        private readonly ILocalizedText _text;
        private readonly AgentBridgeService _bridge;
        private readonly AgentPresence _presence;

        private readonly Label _label;
        private readonly Button _button;
        private readonly CompositeDisposable _disposables = new(7);

        private IVisualElementScheduledItem _hold;
        private string _shownCaption;

        public AgentBadgeView(ILocalizedText text, AgentBridgeService bridge, AgentPresence presence,
            VisualElement root) : base(root)
        {
            _text = text;
            _bridge = bridge;
            _presence = presence;

            _label = Root.Q<Label>("agent-badge-label");
            _button = Root.Q<Button>("agent-badge-stop");
            _label.text = Word;
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();

            _button.SubscribeCallback<ClickEvent>(_ => OnStop()).AddTo(_disposables);
            _bridge.StateChanged.Subscribe(_ => Refresh()).AddTo(_disposables);
            _bridge.StoppedChanged.Subscribe(_ => Refresh()).AddTo(_disposables);
            _bridge.CallFailureChanged.Subscribe(_ => Refresh()).AddTo(_disposables);
            _presence.WorkChanged.Subscribe(OnWorkChanged).AddTo(_disposables);
            _text.LanguageChanged.Subscribe(_ => Refresh()).AddTo(_disposables);

            Refresh();
        }

        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _hold?.Pause();
            _disposables.Dispose();
        }

        private void OnWorkChanged(string caption)
        {
            _hold?.Pause();
            if (caption != null)
            {
                _shownCaption = caption;
                Refresh();
                return;
            }

            _hold = Root.schedule.Execute(() =>
            {
                _shownCaption = _presence.Caption;
                Refresh();
            }).StartingIn(WorkingHoldMs);
        }

        private void OnStop()
        {
            _bridge.StopClients();
            Refresh();
        }

        private void Refresh()
        {
            var visible = !_bridge.Stopped && _bridge.State == AgentBridgeState.Connected;

            Root.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            if (!visible) return;

            var failure = _bridge.CallFailure;
            var working = failure == null && _shownCaption != null;
            Root.EnableInClassList(FailedClass, failure != null);
            Root.EnableInClassList(WorkingClass, working);

            _label.tooltip = failure != null ? _text.Get(ConnectedKey) + ": " + Plain(failure, MaxFailure)
                : working ? _text.Get(WorkingKey, Plain(_shownCaption, MaxCaption))
                : _text.Get(ConnectedKey);
            _button.tooltip = _text.Get(StopTooltipKey);
        }

        // The AI's caption and the game's error are shown as given: no rich-text tags, and cut to a line.
        private static string Plain(string text, int max)
        {
            var plain = text.Replace('<', '[').Replace('>', ']');
            return plain.Length <= max ? plain : plain.Substring(0, max - 3) + "...";
        }
    }
}