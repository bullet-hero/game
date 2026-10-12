using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using BH.SDK.Agent;
using BH.SDK.Agent.Messages;
using BH.SDK.Models.Primitives;
using BH.Services.GameEditor.Agent.Music;
using BH.Services.GameEditor.Agent.Read;
using BH.Services.GameEditor.Agent.Vision;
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
        private readonly AgentVisionHandlers _vision;
        private readonly AgentCaptureHandlers _capture;
        private readonly AgentMusicHandlers _music;
        private readonly AgentBeatgridHandlers _beatgrid;
        private readonly AgentContextHandlers _context;
        private readonly AgentGuideHandlers _guide;
        private readonly AgentPresence _presence;
        private readonly AgentRevealService _reveal;
        private readonly List<IDisposable> _registrations = new();

        public EditorAgentHandlers(AgentHandlerRegistry registry, AgentBatchRunner batch, AgentLevelReader reader,
            AgentLevelHandlers levels, AgentSessionHandlers session, AgentPrefabHandlers prefabs,
            AgentGeneratorHandlers generators, AgentResourceHandlers resources, AgentRawHandlers raw,
            AgentCommandHandlers commands, AgentValidateHandlers validate, AgentVisionHandlers vision,
            AgentCaptureHandlers capture, AgentMusicHandlers music, AgentBeatgridHandlers beatgrid,
            AgentContextHandlers context, AgentGuideHandlers guide, AgentPresence presence,
            AgentRevealService reveal)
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
            _vision = vision;
            _capture = capture;
            _music = music;
            _beatgrid = beatgrid;
            _context = context;
            _guide = guide;
            _presence = presence;
            _reveal = reveal;
        }

        public void Start()
        {
            Add(AgentProtocol.Methods.EditBatch, EditBatch);
            Add(AgentProtocol.Methods.SessionStatus, _session.SessionStatus);

            Add(AgentProtocol.Methods.LevelOutline, _reader.LevelOutline);
            Add(AgentProtocol.Methods.ObjectQuery, _reader.ObjectQuery);
            Add(AgentProtocol.Methods.ObjectGet, _reader.ObjectGet);
            Add(AgentProtocol.Methods.KeysGet, _reader.KeysGet);
            Add(AgentProtocol.Methods.LevelKeysGet, _reader.LevelKeysGet);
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
            Add(AgentProtocol.Methods.GeneratorRun, GeneratorRun);

            Add(AgentProtocol.Methods.ResourceImport, Working("resource import", _resources.Import));
            Add(AgentProtocol.Methods.RawGet, _raw.Get);
            Add(AgentProtocol.Methods.RawSet, Working("raw edit", _raw.Set));
            Add(AgentProtocol.Methods.CommandList, _commands.List);
            Add(AgentProtocol.Methods.CommandRun, Working("command", _commands.Run));
            Add(AgentProtocol.Methods.Validate, _validate.Validate);
            Add(AgentProtocol.Methods.ValidateFix, Working("validation fix", _validate.ValidateFix));

            Add(AgentProtocol.Methods.HistoryGet, _session.HistoryGet);
            Add(AgentProtocol.Methods.HistoryUndo, Working("undo", _session.HistoryUndo));
            Add(AgentProtocol.Methods.HistoryRedo, Working("redo", _session.HistoryRedo));
            Add(AgentProtocol.Methods.ChangesSince, _session.ChangesSince);
            Add(AgentProtocol.Methods.SelectionGet, _session.SelectionGet);
            Add(AgentProtocol.Methods.SelectionSet, _session.SelectionSet);

            Add(AgentProtocol.Methods.ViewSchematic, _vision.ViewSchematic);
            Add(AgentProtocol.Methods.FrameStats, _vision.FrameStats);
            Add(AgentProtocol.Methods.CursorResolve, _vision.CursorResolve);
            Add(AgentProtocol.Methods.ObjectExplain, _vision.ObjectExplain);
            Add(AgentProtocol.Methods.ShapesAtlas, _vision.ShapesAtlasPage);

            Add(AgentProtocol.Methods.ViewCapture, _capture.ViewCapture);
            Add(AgentProtocol.Methods.ViewFilmstrip, _capture.ViewFilmstrip);
            Add(AgentProtocol.Methods.PlayheadGet, _capture.PlayheadGet);
            Add(AgentProtocol.Methods.PlayheadSet, _capture.PlayheadSet);
            Add(AgentProtocol.Methods.PlaybackSet, _capture.PlaybackSet);

            Add(AgentProtocol.Methods.MusicAnalyze, _music.Analyze);
            Add(AgentProtocol.Methods.MusicTable, _music.Table);
            Add(AgentProtocol.Methods.MusicStrip, _music.Strip);
            Add(AgentProtocol.Methods.MusicResolve, _music.Resolve);
            Add(AgentProtocol.Methods.MusicCheck, _music.Check);
            Add(AgentProtocol.Methods.MusicPlay, _music.Play);
            Add(AgentProtocol.Methods.BeatgridPropose, _beatgrid.Propose);
            Add(AgentProtocol.Methods.BeatgridApply, Working("beat grid", _beatgrid.Apply));

            Add(AgentProtocol.Methods.ContextList, _context.List);
            Add(AgentProtocol.Methods.ContextRead, _context.Read);
            Add(AgentProtocol.Methods.ContextWrite, Working("context", _context.Write));
            Add(AgentProtocol.Methods.GuideGet, _guide.Get);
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

            var caption = string.IsNullOrWhiteSpace(request?.Caption)
                ? AgentBatchRunner.DefaultCaption
                : request.Caption;
            EditBatchResult result;
            using (_presence.BeginWork(caption))
                result = _batch.Run(request);

            _reveal.Reveal(_batch.LastAffected);
            return UniTask.FromResult<JToken>(JObject.FromObject(result));
        }

        private async UniTask<JToken> GeneratorRun(JToken parameters, CancellationToken token)
        {
            JToken result;
            using (_presence.BeginWork("generator " + (parameters as JObject)?["id"]))
                result = await _generators.Run(parameters, token);

            _reveal.Reveal(_generators.LastCreated.Select(id => new ObjectId(id)));
            return result;
        }

        // The badge's "working" caption for a write that is not a batch; a capture names its own.
        private Func<JToken, CancellationToken, UniTask<JToken>> Working(string caption,
            Func<JToken, CancellationToken, UniTask<JToken>> handler) => async (parameters, token) =>
        {
            using (_presence.BeginWork(caption))
                return await handler(parameters, token);
        };
    }
}
