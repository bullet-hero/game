using BH.Services.GameEditor.Agent;
using BH.Services.Shared.Agent;
using BH.Shared.Extensions;
using BH.Shared.Localization;
using SimpleUITK;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.ViewsUnmanaged
{
    // Lives in the viewport toggle's row, the one row that never folds away, so Stop stays reachable.
    // A write is over within its frame, so "working" is held for a moment after it ends to be readable.

    /// <summary> The AI presence badge: hidden with no client, "connected", "working: caption" while an AI
    /// write or capture runs, and Stop - which drops the client and refuses it until Allow. </summary>
    public class AgentBadgeView : View
    {
        private const string ConnectedKey = "editor_agent-badge_connected";
        private const string WorkingKey = "editor_agent-badge_working";
        private const string StoppedKey = "editor_agent-badge_stopped";
        private const string StopKey = "editor_agent-badge_stop";
        private const string AllowKey = "editor_agent-badge_allow";
        private const string StopTooltipKey = "editor_agent-badge_stop-tooltip";
        private const string AllowTooltipKey = "editor_agent-badge_allow-tooltip";
        private const string WorkingClass = "agent-badge--working";
        private const long WorkingHoldMs = 1500;
        private const int MaxCaption = 48;

        private readonly ILocalizedText _text;
        private readonly AgentBridgeService _bridge;
        private readonly AgentPresence _presence;

        private readonly Label _label;
        private readonly Button _button;
        private readonly CompositeDisposable _disposables = new(6);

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
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();

            _button.SubscribeCallback<ClickEvent>(_ => OnButton()).AddTo(_disposables);
            _bridge.StateChanged.Subscribe(_ => Refresh()).AddTo(_disposables);
            _bridge.StoppedChanged.Subscribe(_ => Refresh()).AddTo(_disposables);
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

        private void OnButton()
        {
            if (_bridge.Stopped) _bridge.AllowClients();
            else _bridge.StopClients();

            Refresh();
        }

        private void Refresh()
        {
            var stopped = _bridge.Stopped;
            var connected = _bridge.State == AgentBridgeState.Connected;
            var visible = stopped || connected;

            Root.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            if (!visible) return;

            var working = !stopped && _shownCaption != null;
            Root.EnableInClassList(WorkingClass, working);

            _label.text = stopped ? _text.Get(StoppedKey)
                : working ? _text.Get(WorkingKey, Shorten(_shownCaption))
                : _text.Get(ConnectedKey);
            _button.text = _text.Get(stopped ? AllowKey : StopKey);
            _button.tooltip = _text.Get(stopped ? AllowTooltipKey : StopTooltipKey);
        }

        // The caption is the AI's own text: no rich-text tags, and short enough for a toolbar row.
        private static string Shorten(string caption)
        {
            var plain = caption.Replace('<', '[').Replace('>', ']');
            return plain.Length <= MaxCaption ? plain : plain.Substring(0, MaxCaption - 3) + "...";
        }
    }
}
