using System;
using System.Threading;
using BH.SDK.Agent;
using BH.SDK.Agent.Messages;
using BH.SDK.Models.Primitives;
using BH.Services.GameEditor.Services;
using BH.Services.Shared;
using BH.Services.Shared.Agent;
using Cysharp.Threading.Tasks;
using Newtonsoft.Json.Linq;

namespace BH.Services.GameEditor.Agent.Read
{
    /// <summary> <c>prefab_mode.enter</c>, <c>prefab_mode.exit</c> and <c>prefab.overrides</c>: the AI moves
    /// the editor in and out of a template exactly as the author does, through
    /// <see cref="PrefabModeService"/>. </summary>
    public sealed class AgentPrefabHandlers
    {
        private readonly GameData _gameData;
        private readonly PrefabModeService _prefabMode;
        private readonly EditorAgentSession _session;
        private readonly UserActivityMonitor _activity;

        public AgentPrefabHandlers(GameData gameData, PrefabModeService prefabMode, EditorAgentSession session,
            UserActivityMonitor activity)
        {
            _gameData = gameData;
            _prefabMode = prefabMode;
            _session = session;
            _activity = activity;
        }

        public UniTask<JToken> Enter(JToken parameters, CancellationToken token)
        {
            var request = AgentRequest.Read<PrefabModeEnterRequest>(parameters);
            RequireLevel();
            RequireIdle();

            if (!Guid.TryParse(request.Id, out var guid) || guid == Guid.Empty)
                throw new AgentException(AgentErrorCode.InvalidParams,
                    "id must be a prefab id (a GUID); resources_list prints them.");

            var id = new PrefabId(guid);
            if (!_gameData.Level.Resources.Prefabs.ContainsKey(id))
                throw new AgentException(AgentErrorCode.NotFound, $"There is no prefab {guid}.");

            if (!_prefabMode.CanEnter(id))
                throw new AgentException(AgentErrorCode.Refused,
                    $"Prefab {guid} cannot be opened here: it is already open further out, or the nesting " +
                    "is too deep.");

            _prefabMode.EnterPrefabMode(id);
            return Done();
        }

        public UniTask<JToken> Exit(JToken parameters, CancellationToken token)
        {
            var request = AgentRequest.Read<PrefabModeExitRequest>(parameters);
            RequireLevel();
            RequireIdle();

            if (request.All == true) _prefabMode.ExitAllPrefabModes();
            else _prefabMode.ExitPrefabMode();
            return Done();
        }

        public UniTask<JToken> Overrides(JToken parameters, CancellationToken token)
        {
            var request = AgentRequest.Read<PrefabOverridesRequest>(parameters);
            RequireLevel();

            if (!AgentOverrideLines.TryBuild(_gameData.ActiveObjectScope, new ObjectId(request.Id), out var lines,
                    out var error))
                throw new AgentException(AgentErrorCode.NotFound, error);

            return UniTask.FromResult<JToken>(JObject.FromObject(
                AgentScope.Stamp(_gameData, _session, AgentPaging.Page(request, lines))));
        }

        private UniTask<JToken> Done()
            => UniTask.FromResult<JToken>(JObject.FromObject(
                AgentScope.Stamp(_gameData, _session, new PrefabModeResult { Depth = _prefabMode.Depth })));

        private void RequireLevel()
        {
            if (!_gameData.ValidLevel || !_gameData.MetaInfo.IsValid())
                throw new AgentException(AgentErrorCode.NoLevel, "The editor has no level open.");
        }

        private void RequireIdle()
        {
            if (_activity.IsWriteBlocked)
                throw new AgentException(AgentErrorCode.UserBusy,
                    "The author is dragging or scrubbing; retry in a moment.");
        }
    }
}
