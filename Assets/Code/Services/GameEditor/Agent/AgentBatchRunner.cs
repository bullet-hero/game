using System;
using System.Collections.Generic;
using System.Linq;
using BH.Core;
using BH.Core.Services;
using BH.GameEditor;
using BH.GameEditor.Agent;
using BH.GameEditor.Services;
using BH.SDK.Agent;
using BH.SDK.Agent.Messages;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Primitives.Resources;
using BH.SDK.Models.Values;
using BH.SDK.Rules;
using BH.Services.GameEditor.Agent.Read;
using BH.Services.GameEditor.Agent.Steps;
using BH.Services.GameEditor.Utils;
using BH.Services.Shared;
using BH.Services.Shared.Agent;
using BH.Shared.Logging;
using Newtonsoft.Json;

namespace BH.Services.GameEditor.Agent
{
    /// <summary> Runs one <c>edit.batch</c>: the checks in their fixed order, the parse into steps, one
    /// <see cref="OpAgentBatch"/> through <see cref="LevelEditor.Execute"/>, and the answer. </summary>
    public sealed class AgentBatchRunner
    {
        /// <summary> What the History tab shows for a batch that came without a caption. </summary>
        public const string DefaultCaption = "AI edit";

        private readonly LevelEditor _editor;
        private readonly OperationPool _pool;
        private readonly GameData _gameData;
        private readonly EditorAgentSession _session;
        private readonly IAgentWriteGate _gate;
        private readonly IAgentWorldSpace _worldSpace;
        private readonly RegistryManager _registry;
        private readonly List<ObjectId> _lastAffected = new();

        public AgentBatchRunner(LevelEditor editor, OperationPool pool, GameData gameData,
            EditorAgentSession session, IAgentWriteGate gate, IAgentWorldSpace worldSpace = null,
            RegistryManager registry = null, GameResources gameResources = null)
        {
            _gameEffects = AgentResourceLines.GameEffects(gameResources);
            _gameThemes = AgentResourceLines.GameThemes(gameResources, out _gameThemeMatrices);
            _gameFonts = AgentResourceLines.GameFonts(gameResources);
            _gameAudios = AgentResourceLines.GameAudios(gameResources);
            _registry = registry;
            _editor = editor;
            _pool = pool;
            _gameData = gameData;
            _session = session;
            _gate = gate;
            _worldSpace = worldSpace;
        }

        /// <summary> The objects the last applied batch created or touched; empty after a refusal. </summary>
        public IReadOnlyList<ObjectId> LastAffected => _lastAffected;

        private readonly IReadOnlyList<KeyValuePair<EffectId, string>> _gameEffects;
        private readonly IReadOnlyList<KeyValuePair<ThemeId, string>> _gameThemes;
        private readonly IReadOnlyDictionary<ThemeId, Color4Value[]> _gameThemeMatrices;
        private readonly IReadOnlyList<KeyValuePair<FontResourceId, string>> _gameFonts;
        private readonly IReadOnlyList<KeyValuePair<AudioResourceId, string>> _gameAudios;

        private float? ClipLength(BH.SDK.Models.Primitives.Resources.AudioResourceId resource)
            => _registry != null && _registry.Audios.TryGetClip(resource, out var clip) && clip != null
                ? clip.length
                : null;

        /// <summary> <see cref="Run(EditBatchRequest)"/> for a request given as JSON text. </summary>
        public EditBatchResult RunJson(string requestJson)
            => Run(JsonConvert.DeserializeObject<EditBatchRequest>(requestJson));

        /// <exception cref="AgentException"> The batch was not applied; the code says why. </exception>
        public EditBatchResult Run(EditBatchRequest request)
        {
            _lastAffected.Clear();
            if (request == null)
                throw new AgentException(AgentErrorCode.InvalidParams, "edit.batch needs its params.");

            Check(request);

            var level = _gameData.Level;
            var parsed = AgentBatchParser.Parse(request, level.Settings.Fps, _gameData.MetaInfo.Meta,
                Music.AgentTimeContext.OfScope(level, _gameData.ActivePrefabId != null));
            foreach (var step in parsed.Steps)
                if (step is KeyStep key)
                    key.WorldSpace = _worldSpace;

            var context = new AgentStepContext(_pool)
            {
                PlannedCreates = parsed.Creates, ClipLength = ClipLength, GameEffects = _gameEffects,
                GameThemes = _gameThemes, GameThemeMatrices = _gameThemeMatrices, GameFonts = _gameFonts,
                GameAudios = _gameAudios, Registry = _registry,
            };
            var caption = string.IsNullOrWhiteSpace(request.Caption) ? DefaultCaption : request.Caption;
            var batch = _pool.Get<OpAgentBatch>();
            batch.Init(caption, _pool, context, parsed.Steps);

            bool applied;
            using (_session.BeginAiWrite())
            {
                try
                {
                    applied = _editor.Execute(batch, _gameData);
                }
                catch (Exception exception)
                {
                    BHLogger.LogError<AgentBatchRunner>($"edit.batch failed: {exception}");
                    throw new AgentException(AgentErrorCode.Internal,
                        $"{exception.GetType().Name}: {exception.Message}");
                }
            }

            if (!applied) throw Refusal(context, parsed);

            foreach (var pair in context.Created) _lastAffected.Add(pair.Value);
            _lastAffected.AddRange(context.Touched);

            AgentBatchWarnings.Collect(context, level.Settings.FrameDuration, level);
            if (_gameData.ActivePrefabId != null) context.Hint(AgentHintKey.PrefabMode);
            return Answer(context, parsed);
        }

        // The order is the contract: a client told "locked" does not also hear about a stale revision.
        private void Check(EditBatchRequest request)
        {
            if (!_gameData.ValidLevel || _gameData.MetaInfo.Meta == null)
                throw new AgentException(AgentErrorCode.NoLevel, "The editor has no level open.");

            if (_editor.IsLocked)
                throw new AgentException(AgentErrorCode.Locked, "The editor is read-only right now.");

            if (_gate.IsWriteBlocked)
                throw new AgentException(AgentErrorCode.UserBusy,
                    "The author is dragging or scrubbing; retry in a moment.");

            if (request.ExpectedRevision != _session.Revision)
                throw new AgentException(AgentErrorCode.Stale,
                    $"The level is at revision {_session.Revision}, not {request.ExpectedRevision}. " +
                    AgentHintTexts.Of(AgentHintKey.StaleRead),
                    new AgentErrorData { Revision = _session.Revision });

            if (request.Ops == null || request.Ops.Count == 0)
                throw new AgentException(AgentErrorCode.InvalidParams,
                    "ops must be a non-empty array of operation objects, such as " +
                    "[{\"op\":\"name\",\"id\":4,\"value\":\"x\"}].");

            if (request.Ops.Count > AgentRules.MaxBatchOps)
                throw new AgentException(AgentErrorCode.InvalidParams,
                    $"ops holds {request.Ops.Count} operations; at most {AgentRules.MaxBatchOps} per batch.");
        }

        private static AgentException Refusal(AgentStepContext context, ParsedBatch parsed)
        {
            if (context.FailureIndex < 0)
                return new AgentException(AgentErrorCode.Locked, "The editor is read-only right now.");

            var index = parsed.OpIndexOfStep[context.FailureIndex];
            return new AgentException(AgentErrorCode.Refused,
                $"ops[{index}] was refused: {context.FailureReason} Nothing was changed, but object ids the " +
                "batch minted stay spent: ids are never reused, so the next one skips them.",
                new AgentErrorData { Index = index, Reason = context.FailureReason });
        }

        private EditBatchResult Answer(AgentStepContext context, ParsedBatch parsed)
        {
            var warnings = new List<string>(parsed.Warnings);
            for (var i = 0; i < context.Warnings.Count; i++)
                warnings.Add(WithOp(context.Warnings[i], context.WarningSteps[i], parsed));

            var created = new Dictionary<string, int>();
            foreach (var pair in context.Created) created[pair.Key] = pair.Value.value;

            var result = new EditBatchResult
            {
                Revision = _session.Revision,
                SessionId = _session.SessionId,
                Scope = AgentScope.Of(_gameData),
                Created = created,
                Warnings = warnings,
            };

            if (context.CreatedAudio.Count > 0)
            {
                result.CreatedAudio = new Dictionary<string, int>();
                foreach (var pair in context.CreatedAudio) result.CreatedAudio[pair.Key] = pair.Value.value;
            }

            if (context.CreatedPrefabs.Count > 0)
            {
                result.CreatedPrefabs = new Dictionary<string, string>();
                foreach (var pair in context.CreatedPrefabs)
                    result.CreatedPrefabs[pair.Key] = pair.Value.value.ToString();
            }

            if (context.CreatedShapes.Count > 0)
                result.CreatedShapes = ShapesById(context.CreatedShapes);
            if (context.CreatedThemes.Count > 0)
                result.CreatedThemes = context.CreatedThemes.ToDictionary(p => p.Key, p => p.Value.value.ToString());

            if (context.Hints.Count > 0) result.Hints = AgentHintTexts.Build(context.Hints);
            return result;
        }

        /// <summary> A step's warning led by the request's op index, as a refusal names it. </summary>
        public static string WithOp(string warning, int step, ParsedBatch parsed)
            => step < 0 || step >= parsed.OpIndexOfStep.Count || warning.StartsWith("ops[")
                ? warning
                : $"ops[{parsed.OpIndexOfStep[step]}]: {warning}";

        /// <summary> A batch's shape refs grouped under the shape they name, space-separated in batch order:
        /// equal polygons share one shape. </summary>
        public static Dictionary<string, string> ShapesById(IReadOnlyDictionary<string, ShapeId> refs)
        {
            var byId = new Dictionary<string, string>();
            foreach (var pair in refs)
            {
                var id = pair.Value.value.ToString();
                byId[id] = byId.TryGetValue(id, out var named) ? named + " " + pair.Key : pair.Key;
            }

            return byId;
        }
    }
}
