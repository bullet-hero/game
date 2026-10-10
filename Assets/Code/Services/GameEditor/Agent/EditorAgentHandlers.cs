using System;
using System.Collections.Generic;
using System.Threading;
using BH.SDK.Agent;
using BH.SDK.Agent.Messages;
using BH.Services.GameEditor.Agent.Read;
using BH.Services.Shared.Agent;
using Cysharp.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using VContainer.Unity;

namespace BH.Services.GameEditor.Agent
{
    // Registered over whatever the root answers while this scope lives; disposing a registration brings the
    // previous handler back (AgentHandlerRegistry).

    /// <summary> The bridge methods that need the open editor. </summary>
    public sealed class EditorAgentHandlers : IStartable, IDisposable
    {
        private readonly AgentHandlerRegistry _registry;
        private readonly AgentBatchRunner _batch;
        private readonly AgentLevelReader _reader;
        private readonly AgentLevelHandlers _levels;
        private readonly AgentSessionHandlers _session;
        private readonly AgentPrefabHandlers _prefabs;
        private readonly AgentGeneratorHandlers _generators;
        private readonly AgentResourceHandlers _resources;
        private readonly AgentRawHandlers _raw;
        private readonly AgentCommandHandlers _commands;
        private readonly AgentValidateHandlers _validate;
        private readonly List<IDisposable> _registrations = new();

        public EditorAgentHandlers(AgentHandlerRegistry registry, AgentBatchRunner batch, AgentLevelReader reader,
            AgentLevelHandlers levels, AgentSessionHandlers session, AgentPrefabHandlers prefabs,
            AgentGeneratorHandlers generators, AgentResourceHandlers resources, AgentRawHandlers raw,
            AgentCommandHandlers commands, AgentValidateHandlers validate)
        {
            _registry = registry;
            _batch = batch;
            _reader = reader;
            _levels = levels;
            _session = session;
            _prefabs = prefabs;
            _generators = generators;
            _resources = resources;
            _raw = raw;
            _commands = commands;
            _validate = validate;
        }

        public void Start()
        {
            Add(AgentProtocol.Methods.EditBatch, EditBatch);
            Add(AgentProtocol.Methods.SessionStatus, _session.SessionStatus);

            Add(AgentProtocol.Methods.LevelOutline, _reader.LevelOutline);
            Add(AgentProtocol.Methods.ObjectQuery, _reader.ObjectQuery);
            Add(AgentProtocol.Methods.ObjectGet, _reader.ObjectGet);
            Add(AgentProtocol.Methods.KeysGet, _reader.KeysGet);
            Add(AgentProtocol.Methods.EventsGet, _reader.EventsGet);
            Add(AgentProtocol.Methods.ResourcesList, _reader.ResourcesList);
            Add(AgentProtocol.Methods.ShapesFind, _reader.ShapesFind);

            Add(AgentProtocol.Methods.LevelList, _levels.LevelList);
            Add(AgentProtocol.Methods.LevelOpen, _levels.LevelOpen);
            Add(AgentProtocol.Methods.LevelCreate, _levels.LevelCreate);
            Add(AgentProtocol.Methods.LevelSave, _levels.LevelSave);

            Add(AgentProtocol.Methods.PrefabModeEnter, _prefabs.Enter);
            Add(AgentProtocol.Methods.PrefabModeExit, _prefabs.Exit);
            Add(AgentProtocol.Methods.PrefabOverrides, _prefabs.Overrides);

            Add(AgentProtocol.Methods.GeneratorList, _generators.List);
            Add(AgentProtocol.Methods.GeneratorSchema, _generators.Schema);
            Add(AgentProtocol.Methods.GeneratorRun, _generators.Run);

            Add(AgentProtocol.Methods.ResourceImport, _resources.Import);
            Add(AgentProtocol.Methods.RawGet, _raw.Get);
            Add(AgentProtocol.Methods.RawSet, _raw.Set);
            Add(AgentProtocol.Methods.CommandList, _commands.List);
            Add(AgentProtocol.Methods.CommandRun, _commands.Run);
            Add(AgentProtocol.Methods.Validate, _validate.Validate);
            Add(AgentProtocol.Methods.ValidateFix, _validate.ValidateFix);

            Add(AgentProtocol.Methods.HistoryGet, _session.HistoryGet);
            Add(AgentProtocol.Methods.HistoryUndo, _session.HistoryUndo);
            Add(AgentProtocol.Methods.HistoryRedo, _session.HistoryRedo);
            Add(AgentProtocol.Methods.ChangesSince, _session.ChangesSince);
            Add(AgentProtocol.Methods.SelectionGet, _session.SelectionGet);
            Add(AgentProtocol.Methods.SelectionSet, _session.SelectionSet);
        }

        private void Add(string method, Func<JToken, CancellationToken, UniTask<JToken>> handler)
            => _registrations.Add(_registry.Register(method, handler));

        public void Dispose()
        {
            foreach (var registration in _registrations) registration.Dispose();
            _registrations.Clear();
        }

        private UniTask<JToken> EditBatch(JToken parameters, CancellationToken token)
        {
            EditBatchRequest request;
            try
            {
                request = parameters?.ToObject<EditBatchRequest>();
            }
            catch (JsonException exception)
            {
                throw new AgentException(AgentErrorCode.InvalidParams, $"edit.batch params: {exception.Message}");
            }

            return UniTask.FromResult<JToken>(JObject.FromObject(_batch.Run(request)));
        }
    }
}
