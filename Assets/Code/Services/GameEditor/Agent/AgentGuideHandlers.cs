using System.Threading;
using BH.SDK.Agent.Messages;
using BH.Services.GameEditor.Agent.Read;
using BH.Services.Shared;
using BH.Services.Shared.Agent;
using Cysharp.Threading.Tasks;
using Newtonsoft.Json.Linq;
using AgentRequest = BH.Services.GameEditor.Agent.Read.AgentRequest;

namespace BH.Services.GameEditor.Agent
{
    /// <summary> <c>guide.get</c> while the editor is open: <see cref="AgentGuideReader"/>'s page, stamped with
    /// the editor's revision and session. Every other screen answers through <c>RootAgentHandlers</c>.
    /// </summary>
    public sealed class AgentGuideHandlers
    {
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
            var result = await AgentGuideReader.Read(request.Topic, token);
            return JObject.FromObject(AgentScope.Stamp(_gameData, _session, result));
        }
    }
}