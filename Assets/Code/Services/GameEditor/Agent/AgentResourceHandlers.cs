using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using BH.GameEditor;
using BH.SDK.Agent;
using BH.SDK.Agent.Messages;
using BH.SDK.Models.Enums.Resources;
using BH.Services.GameEditor.Agent.Read;
using BH.Services.GameEditor.Services;
using BH.Services.Shared;
using BH.Services.Shared.Agent;
using BH.Services.Shared.Progress;
using Cysharp.Threading.Tasks;
using Newtonsoft.Json.Linq;

namespace BH.Services.GameEditor.Agent
{
    // The service executes its own operation, so the import is ITS history step: the AI flag cannot ride in
    // it and no second node is added. It never takes the busy slot itself, so this handler does.

    /// <summary> <c>resource.import</c>: a file on disk becomes a texture, font or audio resource of the open
    /// level, through the service the Resources tabs use. </summary>
    public sealed class AgentResourceHandlers
    {
        private readonly LevelEditor _editor;
        private readonly GameData _gameData;
        private readonly EditorAgentSession _session;
        private readonly IAgentWriteGate _gate;
        private readonly BusyGateService _busy;
        private readonly LevelResourcesService _resources;

        public AgentResourceHandlers(LevelEditor editor, GameData gameData, EditorAgentSession session,
            IAgentWriteGate gate, BusyGateService busy, LevelResourcesService resources)
        {
            _editor = editor;
            _gameData = gameData;
            _session = session;
            _gate = gate;
            _busy = busy;
            _resources = resources;
        }

        public async UniTask<JToken> Import(JToken parameters, CancellationToken token)
        {
            var request = Read.AgentRequest.Read<ResourceImportRequest>(parameters);
            request.Kind = AgentResourceImport.Normalize(request.Kind);

            AgentWriteGuards.Check(_gameData, _editor, _gate, _session, request.ExpectedRevision);
            AgentWriteGuards.RefuseInPrefabMode(_gameData);
            AgentWriteGuards.RefuseWhenBusy(_busy);
            AgentResourceImport.Check(request.Kind, request.Path, _gameData.ResourceContext.LevelBase);

            if (!_busy.TryEnter(out var slot))
                throw new AgentException(AgentErrorCode.Busy, "A save or an export is running; retry in a moment.");

            using (slot)
            {
                var before = Ids(request.Kind);
                bool added;
                using (_session.BeginAiWrite())
                    added = await Add(request.Kind, request.Path, token);

                var created = Ids(request.Kind).Except(before).ToList();
                if (!added || created.Count != 1)
                    throw new AgentException(AgentErrorCode.Refused,
                        $"The editor could not load {request.Path} as a {request.Kind} (a damaged or unsupported " +
                        "file); see the editor console. No resource was added.",
                        new AgentErrorData { Reason = "load failed" });

                var result = new ResourceImportResult
                {
                    Kind = request.Kind,
                    Id = created[0],
                    File = FileOf(request.Kind, created[0]),
                };
                result.Warnings.Add("The import is its own history step and does not set the AI-generated flag.");
                AgentScope.Stamp(_gameData, _session, result);
                return JObject.FromObject(result);
            }
        }

        private UniTask<bool> Add(string kind, string path, CancellationToken token) => kind switch
        {
            AgentResourceImport.Texture => _resources.AddTexture(ResourceUriType.LevelPath, path, token),
            AgentResourceImport.Font => _resources.AddFont(ResourceUriType.LevelPath, path, token),
            _ => _resources.AddAudio(ResourceUriType.LevelPath, path, token),
        };

        private List<int> Ids(string kind)
        {
            var resources = _gameData.Level.Resources;
            return kind switch
            {
                AgentResourceImport.Texture => resources.Textures.Keys.Select(id => id.value).ToList(),
                AgentResourceImport.Font => resources.Fonts.Keys.Select(id => id.value).ToList(),
                _ => resources.Audios.Keys.Select(id => id.value).ToList(),
            };
        }

        private string FileOf(string kind, int id)
        {
            var resources = _gameData.Level.Resources;
            switch (kind)
            {
                case AgentResourceImport.Texture:
                    return resources.Textures.First(pair => pair.Key.value == id).Value.Sources[0].Uri;
                case AgentResourceImport.Font:
                    return resources.Fonts.First(pair => pair.Key.value == id).Value.Sources[0].Uri;
                default:
                    return resources.Audios.First(pair => pair.Key.value == id).Value.Sources[0].Uri;
            }
        }
    }
}