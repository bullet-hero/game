using System.Runtime.InteropServices;
using BH.SDK.Agent;
using BH.Services.Root.Utils;
using BH.Services.Shared.Agent;
using BH.Shared.Extensions;
using BH.Shared.Localization;
using SimpleUITK;
using UniRx;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.Root.ViewsUnmanaged
{
    // Settings -> Game Editor: the MCP section. It binds to the bridge (which owns local.json), never to
    // SettingsValues, so the tab's Reset leaves it alone. Absent on mobile, where the bridge never starts.

    /// <summary> The MCP foldout on the Settings screen's Game Editor tab: enable, port, what a capture does
    /// to the playhead, revealing AI edits, the delay between AI operations, state, client config. </summary>
    public class McpSettingsView : View
    {
        private const string OffKey = "settings_game-editor_mcp-state-off";
        private const string ListeningKey = "settings_game-editor_mcp-state-listening";
        private const string ConnectedKey = "settings_game-editor_mcp-state-connected";
        private const string StoppedKey = "settings_game-editor_mcp-state-stopped";
        private const int MinFixedPort = 1024;
        private const int MaxPort = 65535;

        private readonly ILocalizedText _text;
        private readonly AgentBridgeService _bridge;

        private readonly Toggle _enabled;
        private readonly IntegerField _port;
        private readonly Toggle _followAi;
        private readonly Toggle _reveal;
        private readonly FloatField _delay;
        private readonly Label _state;
        private readonly Button _copy;
        private readonly CompositeDisposable _disposables = new(9);

        public McpSettingsView(ILocalizedText text, AgentBridgeService bridge, VisualElement root) : base(root)
        {
            _text = text;
            _bridge = bridge;

            _enabled = Root.Q<Toggle>("mcp-enabled");
            _port = Root.Q<IntegerField>("mcp-port");
            _followAi = Root.Q<Toggle>("mcp-follow-ai");
            _reveal = Root.Q<Toggle>("mcp-reveal-edits");
            _delay = Root.Q<FloatField>("mcp-operation-delay");
            _state = Root.Q<Label>("mcp-state");
            _copy = Root.Q<Button>("mcp-copy-config");
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();

            Root.style.display = new StyleEnum<DisplayStyle>(
                Application.isMobilePlatform ? DisplayStyle.None : DisplayStyle.Flex);

            _enabled.SubscribeCallbackValue<bool>(OnEnabledChanged).AddTo(_disposables);
            _port.SubscribeCallbackValue<int>(OnPortChanged).AddTo(_disposables);
            _followAi.SubscribeCallbackValue<bool>(OnFollowAiChanged).AddTo(_disposables);
            _reveal.SubscribeCallbackValue<bool>(OnRevealChanged).AddTo(_disposables);
            _delay.SubscribeCallbackValue<float>(OnDelayChanged).AddTo(_disposables);
            _copy.SubscribeCallback<ClickEvent>(_ => CopyConfig()).AddTo(_disposables);

            _bridge.StateChanged.Subscribe(_ => RefreshState()).AddTo(_disposables);
            _bridge.StoppedChanged.Subscribe(_ => RefreshState()).AddTo(_disposables);
            _text.LanguageChanged.Subscribe(_ => RefreshState()).AddTo(_disposables);

            Push();
        }

        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _disposables.Dispose();
        }

        protected override void ShowImpl()
        {
            base.ShowImpl();
            Push();
        }

        private void Push()
        {
            var settings = _bridge.Settings;
            _enabled.SetValueWithoutNotify(settings.Enabled);
            _port.SetValueWithoutNotify(settings.Port);
            _followAi.SetValueWithoutNotify(settings.PlayheadAfterCapture == PlayheadAfterCapture.FollowAi);
            _reveal.SetValueWithoutNotify(settings.RevealAiEdits);
            _delay.SetValueWithoutNotify(settings.OperationDelay);
            RefreshState();
        }

        private void OnEnabledChanged(ChangeEvent<bool> e)
        {
            var settings = _bridge.Settings;
            settings.Enabled = e.newValue;
            Apply(settings);
        }

        private void OnPortChanged(ChangeEvent<int> e)
        {
            var value = e.newValue;
            if (value != 0 && (value < MinFixedPort || value > MaxPort))
            {
                _port.SetValueWithoutNotify(_bridge.Settings.Port);
                return;
            }

            var settings = _bridge.Settings;
            settings.Port = value;
            Apply(settings);
        }

        private void OnFollowAiChanged(ChangeEvent<bool> e)
        {
            var settings = _bridge.Settings;
            settings.PlayheadAfterCapture = e.newValue ? PlayheadAfterCapture.FollowAi : PlayheadAfterCapture.Return;
            Apply(settings);
        }

        private void OnRevealChanged(ChangeEvent<bool> e)
        {
            var settings = _bridge.Settings;
            settings.RevealAiEdits = e.newValue;
            Apply(settings);
        }

        private void OnDelayChanged(ChangeEvent<float> e)
        {
            var value = Mathf.Clamp(e.newValue, 0f, AgentLocalSettings.MaxOperationDelay);
            if (float.IsNaN(value)) value = 0f;
            if (!Mathf.Approximately(value, e.newValue)) _delay.SetValueWithoutNotify(value);

            var settings = _bridge.Settings;
            settings.OperationDelay = value;
            Apply(settings);
        }

        private void Apply(AgentLocalSettings settings)
        {
            _bridge.Apply(settings);
            RefreshState();
        }

        private void RefreshState()
        {
            var text = _bridge.Stopped ? _text.Get(StoppedKey) : _bridge.State switch
            {
                AgentBridgeState.Listening => _text.Get(ListeningKey, _bridge.Port),
                AgentBridgeState.Connected => _text.Get(ConnectedKey, _bridge.Port),
                _ => _text.Get(OffKey),
            };

            var error = _bridge.LastError;
            _state.text = string.IsNullOrEmpty(error) ? text : text + ": " + error;
        }

        private static void CopyConfig()
        {
            var os = AgentEndpoint.CurrentOs();
            var architecture = RuntimeInformation.OSArchitecture;

            var command = Application.isEditor
                ? McpClientConfig.EditorCommand(os, System.IO.Directory.GetParent(Application.dataPath).FullName,
                    architecture)
                : McpClientConfig.BuildCommand(os, Application.dataPath, architecture);

            GUIUtility.systemCopyBuffer = McpClientConfig.Json(command,
                System.IO.Path.GetFullPath(AgentEndpoint.PathIn(Application.persistentDataPath)));
        }
    }
}
