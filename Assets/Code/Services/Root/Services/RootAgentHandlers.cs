using System;
using System.Threading;
using BH.SDK.Agent;
using BH.SDK.Agent.Messages;
using BH.Services.Shared.Agent;
using Cysharp.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using VContainer.Unity;

namespace BH.Services.Root.Services
{
    // Answers while no editor is open. The editor registers its own session.status over this one and,
    // when its scope ends, disposing that registration brings this one back.

    /// <summary> The bridge methods that make sense on every screen. </summary>
    public sealed class RootAgentHandlers : IStartable, IDisposable
    {
        private const string NoScreen = "none";

        private readonly AgentHandlerRegistry _registry;
        private readonly ScopeManager _scopes;
        private readonly AppNavigationService _navigation;
        private IDisposable _status;
        private IDisposable _navigate;
        private IDisposable _guide;

        public RootAgentHandlers(AgentHandlerRegistry registry, ScopeManager scopes, AppNavigationService navigation)
        {
            _registry = registry;
            _scopes = scopes;
            _navigation = navigation;
        }

        public void Start()
        {
            _status = _registry.Register(AgentProtocol.Methods.SessionStatus, SessionStatus);
            _navigate = _registry.Register(AgentProtocol.Methods.AppNavigate, AppNavigate);
            _guide = _registry.Register(AgentProtocol.Methods.GuideGet, GuideGet);
        }

        public void Dispose()
        {
            _status?.Dispose();
            _navigate?.Dispose();
            _guide?.Dispose();
        }

        private async UniTask<JToken> AppNavigate(JToken parameters, CancellationToken token)
        {
            AppNavigateRequest request;
            try
            {
                request = parameters == null || parameters.Type == JTokenType.Null
                    ? new AppNavigateRequest()
                    : parameters.ToObject<AppNavigateRequest>();
            }
            catch (JsonException exception)
            {
                throw new AgentException(AgentErrorCode.InvalidParams, $"AppNavigateRequest: {exception.Message}");
            }

            var result = await _navigation.Navigate(request?.Args, token);
            return JObject.FromObject(result);
        }

        // The guide is static public docs: the first thing a session reads, often before any editor is open.
        private async UniTask<JToken> GuideGet(JToken parameters, CancellationToken token)
        {
            GuideGetRequest request;
            try
            {
                request = parameters == null || parameters.Type == JTokenType.Null
                    ? new GuideGetRequest()
                    : parameters.ToObject<GuideGetRequest>();
            }
            catch (JsonException exception)
            {
                throw new AgentException(AgentErrorCode.InvalidParams, $"GuideGetRequest: {exception.Message}");
            }

            var result = await AgentGuideReader.Read(request?.Topic, token);
            result.SessionId = string.Empty;
            return JObject.FromObject(result);
        }

        private UniTask<JToken> SessionStatus(JToken parameters, CancellationToken token)
        {
            var result = new SessionStatusResult
            {
                Screen = ScreenName(_scopes.ActiveKey),
                SessionId = string.Empty,
            };

            return UniTask.FromResult<JToken>(JObject.FromObject(result));
        }

        private static string ScreenName(string key) => string.IsNullOrEmpty(key) ? NoScreen : key.ToLowerInvariant();
    }
}
