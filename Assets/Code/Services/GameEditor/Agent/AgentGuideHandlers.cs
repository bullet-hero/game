using System.Threading;
using BH.Core.Utils;
using BH.SDK.Agent;
using BH.SDK.Agent.Messages;
using BH.Services.GameEditor.Agent.Read;
using BH.Services.Shared;
using BH.Services.Shared.Agent;
using Cysharp.Threading.Tasks;
using Newtonsoft.Json.Linq;
using AgentRequest = BH.Services.GameEditor.Agent.Read.AgentRequest;

namespace BH.Services.GameEditor.Agent
{
    // Read the way every StreamingAssets file is (UnityWebRequest), so the same code compiles and reads on a
    // platform whose StreamingAssets sit inside the package. The pages are rendered by Services.Editor.

    /// <summary> <c>guide.get</c>: one topic of the AI's guide, rendered from the public docs into
    /// StreamingAssets (<see cref="AgentGuideManifest"/>). </summary>
    public sealed class AgentGuideHandlers
    {
        private const int ReadTimeoutSeconds = 5;

        private readonly GameData _gameData;
        private readonly EditorAgentSession _session;

        public AgentGuideHandlers(GameData gameData, EditorAgentSession session)
        {
            _gameData = gameData;
            _session = session;
        }

        public async UniTask<JToken> Get(JToken parameters, CancellationToken token)
        {
            var request = AgentRequest.Read<GuideGetRequest>(parameters);
            var topic = string.IsNullOrWhiteSpace(request.Topic) ? AgentGuideManifest.Index : request.Topic.Trim();

            if (!AgentGuideManifest.TryGet(topic, out _))
                throw new AgentException(AgentErrorCode.NotFound,
                    $"There is no guide topic \"{topic}\". Topics: {AgentGuideManifest.Names()}.");

            var path = PathUtils.GetPath(BasePathType.StreamingAssets, AgentGuideManifest.FilePath(topic));
            var text = await WebRequestUtils.LoadText(path, ReadTimeoutSeconds, token, logFailures: false);
            if (text == null)
                throw new AgentException(AgentErrorCode.NotFound,
                    $"The guide is not rendered here: {path} is missing. Ask the author to run " +
                    "Tools/MCP/Render Guide in the Unity Editor; a player build renders it by itself.",
                    new AgentErrorData { Reason = "guide not rendered" });

            var result = new GuideGetResult { Topic = topic, Content = text };
            return JObject.FromObject(AgentScope.Stamp(_gameData, _session, result));
        }
    }
}
