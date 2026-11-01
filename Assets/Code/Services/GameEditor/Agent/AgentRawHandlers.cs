using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using BH.GameEditor;
using BH.GameEditor.Operations;
using BH.GameEditor.Raw;
using BH.GameEditor.Services;
using BH.SDK.Agent;
using BH.SDK.Agent.Messages;
using BH.SDK.Models;
using BH.SDK.Models.Enums.Meta;
using BH.SDK.Serialization;
using BH.Services.GameEditor.Agent.Read;
using BH.Services.GameEditor.Services;
using BH.Services.GameEditor.Utils;
using BH.Services.Shared;
using BH.Services.Shared.Agent;
using BH.Services.Shared.Progress;
using BH.Shared.Logging;
using Cysharp.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace BH.Services.GameEditor.Agent
{
    // Raw validates nothing on purpose (GameEditor/Raw/AGENTS.md), so the answer carries the findings the edit
    // introduced. The AI's draft is its own copy, never the author's Raw session: RawEditService is asked only
    // whether that session is open.

    /// <summary> <c>raw.get</c> and <c>raw.set</c>: the level file as an addressable tree. </summary>
    public sealed class AgentRawHandlers
    {
        private const int MaxSummary = 120;
        private const int MaxListed = 50;

        private static readonly string AiFlagPath = RawRules.MetaRootPath + "." + AiFlagName();

        private readonly RawTreeBuilder _builder = new();

        private readonly LevelEditor _editor;
        private readonly OperationPool _pool;
        private readonly GameData _gameData;
        private readonly EditorAgentSession _session;
        private readonly IAgentWriteGate _gate;
        private readonly BusyGateService _busy;
        private readonly RawEditService _raw;
        private readonly SerializationService _serialization;
        private readonly AgentValidateHandlers _validate;

        public AgentRawHandlers(LevelEditor editor, OperationPool pool, GameData gameData,
            EditorAgentSession session, IAgentWriteGate gate, BusyGateService busy, RawEditService raw,
            SerializationService serialization, AgentValidateHandlers validate)
        {
            _editor = editor;
            _pool = pool;
            _gameData = gameData;
            _session = session;
            _gate = gate;
            _busy = busy;
            _raw = raw;
            _serialization = serialization;
            _validate = validate;
        }

        public UniTask<JToken> Get(JToken parameters, CancellationToken token)
        {
            var request = Read.AgentRequest.Read<RawGetRequest>(parameters);
            if (!_gameData.ValidLevel || _gameData.MetaInfo.Meta == null)
                throw new AgentException(AgentErrorCode.NoLevel, "The editor has no level open.");

            var result = string.IsNullOrWhiteSpace(request.Path) ? Roots() : Describe(request);
            AgentScope.Stamp(_gameData, _session, result);
            return UniTask.FromResult<JToken>(JObject.FromObject(result));
        }

        public async UniTask<JToken> Set(JToken parameters, CancellationToken token)
        {
            var request = Read.AgentRequest.Read<RawSetRequest>(parameters);

            AgentWriteGuards.Check(_gameData, _editor, _gate, _session, request.ExpectedRevision);
            AgentWriteGuards.RefuseInPrefabMode(_gameData);
            AgentWriteGuards.RefuseWhenBusy(_busy);

            if (_raw.CurrentState != RawEditService.State.ReadOnly)
                throw new AgentException(AgentErrorCode.UserBusy,
                    "The author has a Raw edit session open; retry once it is closed.");
            if (request.Value == null)
                throw new AgentException(AgentErrorCode.InvalidParams, "value is required (null is JSON null).");

            // Cheap refusals first, on the live model.
            var live = Resolve(_gameData.Level, _gameData.MetaInfo.Meta, request.Path);
            if (live.Slot == RawSlot.Root)
                throw new AgentException(AgentErrorCode.InvalidParams,
                    "A root cannot be replaced; set a node below it.");

            var level = _gameData.Level;
            var meta = _gameData.MetaInfo.Meta;
            Level beforeLevel = null, afterLevel = null;
            LevelMeta beforeMeta = null, afterMeta = null;
            List<AgentFinding> before = null;
            await UniTask.RunOnThreadPool(() =>
            {
                beforeLevel = level.Copy();
                beforeMeta = meta.Copy();
                afterLevel = level.Copy();
                afterMeta = meta.Copy();
                before = _validate.Analyze(level.Copy(), meta.Copy());
            }, cancellationToken: token);

            AgentWriteGuards.Check(_gameData, _editor, _gate, _session, request.ExpectedRevision);

            var node = Resolve(afterLevel, afterMeta, request.Path);
            Write(node, request.Value);
            if (afterMeta.LevelAiGenerated != AiGeneration.Yes && request.Path.Trim() != AiFlagPath)
                afterMeta.LevelAiGenerated = AiGeneration.Yes;

            var after = await UniTask.RunOnThreadPool(() => _validate.Analyze(afterLevel, afterMeta),
                cancellationToken: token);

            AgentWriteGuards.Check(_gameData, _editor, _gate, _session, request.ExpectedRevision);

            var operation = _pool.Get<OpLevelRawEdit>();
            operation.Init(beforeLevel, afterLevel, beforeMeta, afterMeta);

            bool applied;
            using (_session.BeginAiWrite())
            {
                try
                {
                    applied = _editor.Execute(operation, _gameData);
                }
                catch (Exception exception)
                {
                    BHLogger.LogError<AgentRawHandlers>($"raw.set failed: {exception}");
                    throw new AgentException(AgentErrorCode.Internal,
                        $"{exception.GetType().Name}: {exception.Message}");
                }
            }

            if (!applied)
                throw new AgentException(AgentErrorCode.Refused, "The editor refused the edit. Nothing was changed.",
                    new AgentErrorData { Reason = "refused" });

            var fresh = AgentValidationLines.NewSince(before, after);
            var result = new RawSetResult { Path = request.Path.Trim(), NewIssueCount = fresh.Count };

            // A leaf's setter may normalise what it is given, so the answer reads it back from the file.
            var written = Resolve(_gameData.Level, _gameData.MetaInfo.Meta, request.Path);
            if (written.Kind == RawNodeKind.Leaf)
            {
                result.Stored = ValueOf(written);
                if (!JToken.DeepEquals(result.Stored, request.Value) && !SameText(result.Stored, request.Value))
                    result.Warnings.Add($"The file holds {result.Stored.ToString(Formatting.None)}, not the " +
                                        $"{request.Value.ToString(Formatting.None)} given: the field normalised it.");
            }

            result.NewIssues.AddRange(fresh.Take(MaxListed).Select(finding => finding.Line));
            if (request.Path.Trim().StartsWith(ShapesPath, StringComparison.Ordinal))
                result.Warnings.Add("Shapes written here are data only: their meshes are built when the level is " +
                                    "reopened, so until then they collide but draw nothing. edit_batch shapedef " +
                                    "defines a shape that draws at once.");
            if (ResourceIdsDiffer(beforeLevel, afterLevel))
                result.Warnings.Add("Resource ids changed. The registries are not rebuilt: textures, fonts and " +
                                    "audio keep resolving against the old ids until the level is reloaded.");

            AgentScope.Stamp(_gameData, _session, result);
            return JObject.FromObject(result);
        }

        private RawNode Resolve(Level level, LevelMeta meta, string path)
        {
            if (AgentRawPaths.TryResolve(_builder, level, meta, path, out var node, out var error)) return node;

            throw new AgentException(AgentErrorCode.NotFound, error);
        }

        private RawGetResult Roots()
        {
            var result = new RawGetResult { Path = string.Empty, Kind = "Roots", Type = string.Empty, Total = 2 };
            result.Summary = "the two roots of a level";
            foreach (var (name, path, value) in new[]
                     {
                         (RawRules.LevelRootName, RawRules.LevelRootPath, (object)_gameData.Level),
                         (RawRules.MetaRootName, RawRules.MetaRootPath, _gameData.MetaInfo.Meta),
                     })
            {
                var root = _builder.BuildRoot(name, path, value);
                result.Children.Add(Line(root));
            }

            return result;
        }

        private RawGetResult Describe(RawGetRequest request)
        {
            var node = Resolve(_gameData.Level, _gameData.MetaInfo.Meta, request.Path);
            var result = new RawGetResult
            {
                Path = node.Path,
                Kind = node.Kind.ToString(),
                Type = TypeName(node.Kind == RawNodeKind.Leaf
                    ? node.DeclaredType
                    : node.Read()?.GetType()
                      ?? node.DeclaredType),
                Summary = RawValueCodec.Summarize(node, _serialization.Serializer, MaxSummary),
            };

            if (node.Kind == RawNodeKind.Leaf)
            {
                result.Value = ValueOf(node);
                return result;
            }

            _builder.ExpandChunk(node, 1);
            result.Total = node.TotalCount;
            AgentPaging.Window(request, node.TotalCount, out var start, out var end);
            result.Offset = start;

            var missing = end - node.LoadedCount;
            if (missing > 0) _builder.ExpandChunk(node, missing);
            for (var i = start; i < end && node.Children != null && i < node.Children.Count; i++)
                result.Children.Add(Line(node.Children[i]));

            return result;
        }

        // What the node holds, not what its slot is declared as (a shape in a RectObject slot reads ShapeObject),
        // with C# generics instead of the CLR's backtick names.
        private static string TypeName(Type type)
        {
            if (type == null) return string.Empty;
            if (!type.IsGenericType) return type.Name;

            var name = type.Name;
            var tick = name.IndexOf('`');
            if (tick >= 0) name = name.Substring(0, tick);
            return $"{name}<{string.Join(", ", type.GetGenericArguments().Select(TypeName))}>";
        }

        private string Line(RawNode node)
            => $"{node.Path} | {node.Name} | {node.Kind} | " +
               RawValueCodec.Summarize(node, _serialization.Serializer, MaxSummary);

        // The wire form raw.set takes back: a leaf's text, parsed so a number stays a number.
        private JToken ValueOf(RawNode node)
        {
            var text = RawValueCodec.ToText(node.Read(), node.DeclaredType, _serialization.Serializer);
            switch (RawValueCodec.ResolveEditor(node.DeclaredType))
            {
                case RawEditorKind.Text:
                case RawEditorKind.Enum:
                    return new JValue(text);
                default:
                    try
                    {
                        return JToken.Parse(text);
                    }
                    catch (JsonException)
                    {
                        return new JValue(text);
                    }
            }
        }

        private void Write(RawNode node, JToken value)
        {
            var kind = RawValueCodec.ResolveEditor(node.DeclaredType);
            var text = kind is RawEditorKind.Text or RawEditorKind.Enum && value.Type == JTokenType.String
                ? value.Value<string>()
                : value.ToString(Formatting.None);

            if (!RawValueCodec.TryParse(text, node.DeclaredType, _serialization.Serializer, out var parsed,
                    out var error))
                throw new AgentException(AgentErrorCode.InvalidParams,
                    $"value does not read as {node.DeclaredType?.Name}: {error}");

            try
            {
                if (!node.Write(parsed))
                    throw new AgentException(AgentErrorCode.InvalidParams, "This slot cannot be written.");
            }
            catch (TargetInvocationException exception)
            {
                throw new AgentException(AgentErrorCode.InvalidParams,
                    $"The slot refused the value: {exception.InnerException?.Message}");
            }
            catch (ArgumentException exception)
            {
                throw new AgentException(AgentErrorCode.InvalidParams,
                    $"The slot refused the value: {exception.Message}");
            }
        }

        private const string ShapesPath = "level.resources.shapes";

        // A bool stored as its text ("False" for false) is the same value, not a normalisation worth a warning.
        private static bool SameText(JToken stored, JToken given)
            => stored is JValue a && given is JValue b
                                  && string.Equals(a.ToString(), b.ToString(), StringComparison.OrdinalIgnoreCase);

        private static bool ResourceIdsDiffer(Level before, Level after)
            => !SameKeys(before.Resources.Textures, after.Resources.Textures)
               || !SameKeys(before.Resources.Fonts, after.Resources.Fonts)
               || !SameKeys(before.Resources.Audios, after.Resources.Audios);

        private static bool SameKeys<TKey, TValue>(Dictionary<TKey, TValue> left, Dictionary<TKey, TValue> right)
            => left.Count == right.Count && left.Keys.All(right.ContainsKey);

        private static string AiFlagName()
            => typeof(LevelMeta).GetProperty(nameof(LevelMeta.LevelAiGenerated))
                ?.GetCustomAttribute<JsonPropertyAttribute>()?.PropertyName;
    }
}
