using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using BH.GameEditor;
using BH.GameEditor.Agent;
using BH.GameEditor.Operations;
using BH.GameEditor.Services;
using BH.SDK.Agent;
using BH.SDK.Agent.Messages;
using BH.SDK.Generators;
using BH.SDK.Models.Enums.Meta;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.Services.GameEditor.Agent.Read;
using BH.Services.GameEditor.Agent.Steps;
using BH.Services.GameEditor.Services;
using BH.Services.GameEditor.Utils;
using BH.Services.Shared;
using BH.Services.Shared.Agent;
using BH.Shared.Localization;
using BH.Shared.Logging;
using Cysharp.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace BH.Services.GameEditor.Agent
{
    // The guards, their order and the one-undo-step shape are edit.batch's: the run rides in an OpAgentBatch,
    // so the AI flag lands in the same history node.

    /// <summary> <c>generator.list</c>, <c>generator.schema</c> and <c>generator.run</c>: the scope generators
    /// the author's Generators window offers, driven by parameters instead of a form. </summary>
    public sealed class AgentGeneratorHandlers
    {
        private const string English = "en";
        private const string HintPrefix = "hint_";
        private const string HintBodySuffix = "_body";
        private const int MaxDescription = 220;

        private static readonly Regex Tags = new("<[^>]*>", RegexOptions.Compiled);
        private static readonly Regex Spaces = new(@"\s+", RegexOptions.Compiled);

        private readonly LevelEditor _editor;
        private readonly OperationPool _pool;
        private readonly GameData _gameData;
        private readonly EditorAgentSession _session;
        private readonly IAgentWriteGate _gate;
        private readonly GeneratorExternalInputsService _inputs;
        private readonly ILocalizedText _text;
        private int[] _lastCreated = Array.Empty<int>();

        public AgentGeneratorHandlers(LevelEditor editor, OperationPool pool, GameData gameData,
            EditorAgentSession session, IAgentWriteGate gate, GeneratorExternalInputsService inputs,
            ILocalizedText text)
        {
            _editor = editor;
            _pool = pool;
            _gameData = gameData;
            _session = session;
            _gate = gate;
            _inputs = inputs;
            _text = text;
        }

        /// <summary> The object ids the last applied run created; empty after a refusal. </summary>
        public IReadOnlyList<int> LastCreated => _lastCreated;

        /// <summary> One handler by method name, JSON text in and out, so a test needs no Newtonsoft. </summary>
        public string CallJson(string method, string requestJson)
        {
            var parameters = string.IsNullOrWhiteSpace(requestJson) ? null : JToken.Parse(requestJson);
            var answer = method switch
            {
                AgentProtocol.Methods.GeneratorList => ListCore(parameters),
                AgentProtocol.Methods.GeneratorSchema => SchemaCore(parameters),
                AgentProtocol.Methods.GeneratorRun => RunCore(parameters),
                _ => throw new ArgumentException($"{method} is not a generator method.", nameof(method)),
            };

            return answer.ToString(Formatting.None);
        }

        public UniTask<JToken> List(JToken parameters, CancellationToken token)
            => UniTask.FromResult(ListCore(parameters));

        public UniTask<JToken> Schema(JToken parameters, CancellationToken token)
            => UniTask.FromResult(SchemaCore(parameters));

        public UniTask<JToken> Run(JToken parameters, CancellationToken token)
            => UniTask.FromResult(RunCore(parameters));

        private JToken ListCore(JToken parameters)
        {
            var request = Read.AgentRequest.Read<AgentPagedRequest>(parameters);
            var lines = new List<string>();
            foreach (var generator in ScopeGenerators())
            {
                var needs = new List<string>();
                if (generator.Requirements.HasFlag(GeneratorRequirements.Selection)) needs.Add("selection");
                if (generator.Requirements.HasFlag(GeneratorRequirements.LevelScope)) needs.Add("level scope");
                if (generator.Requirements.HasFlag(GeneratorRequirements.ExternalAnalysis)) needs.Add("level data");

                lines.Add($"{generator.NameKey} [{generator.Kind}] {NameOf(generator)}" +
                          $"{(needs.Count > 0 ? " (needs " + string.Join(", ", needs) + ")" : string.Empty)}" +
                          $" - {DescriptionOf(generator)}");
            }

            return JObject.FromObject(AgentScope.Stamp(_gameData, _session, AgentPaging.Page(request, lines)));
        }

        private JToken SchemaCore(JToken parameters)
        {
            var request = Read.AgentRequest.Read<GeneratorSchemaRequest>(parameters);
            var generator = Find(request.Id);

            return JObject.FromObject(AgentScope.Stamp(_gameData, _session, new GeneratorSchemaResult
            {
                Id = generator.NameKey,
                Description = DescriptionOf(generator),
                Schema = GeneratorSchema.Build(generator),
            }));
        }

        private JToken RunCore(JToken parameters)
        {
            _lastCreated = Array.Empty<int>();
            var request = Read.AgentRequest.Read<GeneratorRunRequest>(parameters);
            Check(request);

            var generator = Find(request.Id);
            var level = _gameData.Level;
            var framerate = level.Settings.Fps;
            var time = Music.AgentTimeContext.OfScope(level, _gameData.ActivePrefabId != null);

            var step = new GeneratorRunStep
            {
                Generator = generator,
                Inputs = _inputs,
                Start = ParseFrame(request.Start, "start", framerate, time),
                End = ParseFrame(request.End, "end", framerate, time),
                ParentId = request.Parent ?? 0,
                Seed = ToSeed(request.Seed),
                Selection = request.Selection?.ToArray() ?? Array.Empty<int>(),
                GroupName = request.GroupName,
                SplitLayers = request.SplitLayers == true,
                ConfirmDangerous = request.ConfirmDangerous == true,
            };
            if (request.Layer.HasValue)
            {
                step.Layer = request.Layer.Value;
                step.LayerGiven = true;
            }

            var warnings = new List<string>();
            step.Parameters = BuildParameters(generator, request.Parameters, warnings);

            var steps = new List<IAgentStep> { step };
            if (_gameData.MetaInfo.Meta.LevelAiGenerated != AiGeneration.Yes) steps.Add(new AiGeneratedStep());

            var context = new AgentStepContext(_pool);
            var caption = string.IsNullOrWhiteSpace(request.Caption)
                ? "Generator: " + generator.NameKey
                : request.Caption;
            var batch = _pool.Get<OpAgentBatch>();
            batch.Init(caption, _pool, context, steps);

            bool applied;
            using (_session.BeginAiWrite())
            {
                try
                {
                    applied = _editor.Execute(batch, _gameData);
                }
                catch (Exception exception)
                {
                    BHLogger.LogError<AgentGeneratorHandlers>($"generator.run failed: {exception}");
                    throw new AgentException(AgentErrorCode.Internal,
                        $"{exception.GetType().Name}: {exception.Message}");
                }
            }

            if (!applied) throw Refusal(generator, context);

            _lastCreated = step.CreatedIds;
            warnings.AddRange(context.Warnings);
            WarnFewerThanCount(step, warnings);
            WarnHarmlessBullets(generator, step, warnings);
            if (_gameData.ActivePrefabId != null) context.Hint(AgentHintKey.PrefabMode);

            var result = new GeneratorRunResult
            {
                Id = generator.NameKey,
                CreatedCount = step.CreatedIds.Length,
                Created = AsRuns(step.CreatedIds),
                Warnings = warnings,
            };
            AgentScope.Stamp(_gameData, _session, result);
            if (context.Hints.Count > 0) result.Hints = AgentHintTexts.Build(context.Hints);
            return JObject.FromObject(result);
        }

        // The order is the contract: a client told "locked" does not also hear about a stale revision.
        private void Check(GeneratorRunRequest request)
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
        }

        private static IEnumerable<IScopeGenerator> ScopeGenerators()
            => GeneratorRegistry.All.OfType<IScopeGenerator>();

        private static IScopeGenerator Find(string id)
        {
            if (string.IsNullOrWhiteSpace(id))
                throw new AgentException(AgentErrorCode.InvalidParams, "id must name a generator; generator_list.");

            if (!GeneratorRegistry.TryGet(id, out var generator))
                throw new AgentException(AgentErrorCode.NotFound, $"There is no generator \"{id}\"; generator_list.");

            return generator as IScopeGenerator ?? throw new AgentException(AgentErrorCode.InvalidParams,
                $"{id} builds a whole level; use level_create. generator_list shows the ones that write into " +
                "the open level.");
        }

        private static int ParseFrame(JToken token, string field, int framerate, TimeAddressContext time)
        {
            if (token == null || token.Type == JTokenType.Null)
                throw new AgentException(AgentErrorCode.InvalidParams, $"{field} is required.");

            if (TimeAddress.TryParseFrame(token, framerate, time, out var frame, out var error)) return frame;
            throw new AgentException(AgentErrorCode.InvalidParams, $"\"{field}\": {error}");
        }

        private static uint ToSeed(long? seed)
        {
            if (!seed.HasValue) return 0;
            if (seed.Value < 0 || seed.Value > uint.MaxValue)
                throw new AgentException(AgentErrorCode.InvalidParams, $"seed must be 0 to {uint.MaxValue}.");
            return (uint)seed.Value;
        }

        private object BuildParameters(IGenerator generator, JObject values, List<string> warnings)
        {
            var parameters = generator.CreateDefaultParameters();
            if (values == null) return parameters;

            try
            {
                values = ResolveShapeNames(generator, values);
                GeneratorSchema.Apply(generator, parameters, values, warnings);
            }
            catch (AgentValueException exception)
            {
                throw new AgentException(AgentErrorCode.InvalidParams, exception.Message);
            }

            return parameters;
        }

        // A generator places only what its timing fits into [start, end) (a stagger, a travel time), silently.
        private static void WarnFewerThanCount(GeneratorRunStep step, List<string> warnings)
        {
            var field = step.Parameters?.GetType().GetField(CountField);
            if (field == null || field.FieldType != typeof(int)) return;

            var asked = (int)field.GetValue(step.Parameters);
            if (step.CreatedIds.Length >= asked) return;

            warnings.Add($"{CountField} {asked} asked, {step.CreatedIds.Length} objects created (groups included): " +
                         "the rest did not fit [start, end) with the generator's timing; widen the window or " +
                         "shorten its stagger.");
        }

        private const string CountField = "Count";

        // A bullet generator's Collider defaults to none, so its bullets cannot hurt anyone unless asked to.
        private void WarnHarmlessBullets(IGenerator generator, GeneratorRunStep step, List<string> warnings)
        {
            if (!generator.NameKey.StartsWith(BulletPrefix, StringComparison.Ordinal)) return;

            var scope = _gameData.ActiveObjectScope;
            var shapes = 0;
            foreach (var id in step.CreatedIds)
            {
                if (scope == null || !scope.Objects.TryGetValue(new ObjectId(id), out var obj)
                    || obj is not ShapeObject shape)
                    continue;
                if (shape.ColliderId.IsEnabled()) return;
                shapes++;
            }

            if (shapes == 0) return;
            warnings.Add($"none of the {shapes} shapes has a collider, so nothing here can hurt the player; run " +
                         "it again with parameters.Collider (\"Circle\", \"Square\" or a shape id) for a hazard.");
        }

        private const string BulletPrefix = "gen_bullet_";

        // A shape field takes a catalog name as well as a guid, as the shape verb does.
        private JObject ResolveShapeNames(IGenerator generator, JObject values)
        {
            JObject copy = null;
            foreach (var field in GeneratorSchema.OrderedFields(generator))
            {
                if (field.FieldType != typeof(ShapeId) || !values.TryGetValue(field.Name, out var token)) continue;
                if (token.Type != JTokenType.String || Guid.TryParse(token.Value<string>(), out _)) continue;

                if (!ShapeStep.TryFindShape(_gameData.Level, token.Value<string>(), out var shapeId, out var error))
                    throw new AgentValueException("parameters." + field.Name, error);

                copy ??= (JObject)values.DeepClone();
                copy[field.Name] = shapeId.value.ToString();
            }

            return copy ?? values;
        }

        private static AgentException Refusal(IGenerator generator, AgentStepContext context)
        {
            var reason = context.FailureReason ?? "The editor refused it.";
            if (reason == $"{GeneratorRunStep.StepVerb} was refused by the editor.")
                reason = generator.Kind == GeneratorKind.Modifier
                    ? $"{generator.NameKey} found nothing to change with these parameters in [start, end)."
                    : $"{generator.NameKey} produced nothing in [start, end) with these parameters.";

            return new AgentException(AgentErrorCode.Refused,
                $"generator.run was refused: {reason} Nothing was changed.",
                new AgentErrorData { Reason = reason });
        }

        // Ids from one run are mostly consecutive, so they travel as runs.
        public static List<string> AsRuns(int[] ids)
        {
            var runs = new List<string>();
            if (ids.Length == 0) return runs;

            var sorted = (int[])ids.Clone();
            Array.Sort(sorted);

            var first = sorted[0];
            var last = first;
            for (var i = 1; i <= sorted.Length; i++)
            {
                if (i < sorted.Length && sorted[i] == last + 1)
                {
                    last = sorted[i];
                    continue;
                }

                runs.Add(first == last ? first.ToString() : $"{first}-{last}");
                if (i < sorted.Length) first = last = sorted[i];
            }

            return runs;
        }

        private string NameOf(IGenerator generator)
            => _text != null && _text.TryGetTemplate(generator.NameKey, English, out var name)
                             && !string.IsNullOrWhiteSpace(name)
                ? name
                : GeneratorTextService.Humanize(generator.NameKey);

        // English, whatever the author's language: the hint's first paragraph, without its markup.
        private string DescriptionOf(IGenerator generator)
        {
            if (_text == null
                || !_text.TryGetTemplate(HintPrefix + generator.NameKey + HintBodySuffix, English, out var body)
                || string.IsNullOrWhiteSpace(body))
                return NameOf(generator);

            var paragraph = body.Replace("\r", string.Empty).Split(new[] { "\n\n" }, StringSplitOptions.None)[0];
            var line = Spaces.Replace(Tags.Replace(paragraph, string.Empty), " ").Trim();
            if (line.Length <= MaxDescription) return line;

            var builder = new StringBuilder(line, 0, MaxDescription, MaxDescription + 3);
            return builder.Append("...").ToString();
        }
    }
}