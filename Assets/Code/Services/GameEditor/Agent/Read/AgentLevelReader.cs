using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using BH.Core;
using BH.Core.Utils;
using BH.SDK.Agent;
using BH.SDK.Agent.Messages;
using BH.SDK.Models;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Services.Shapes;
using BH.SDK.Utils;
using BH.Services.GameEditor.Agent.Music;
using BH.Services.GameEditor.Agent.Steps;
using BH.Services.Shared;
using BH.Services.Shared.Agent;
using BH.Services.Shared.Search.Models;
using Cysharp.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace BH.Services.GameEditor.Agent.Read
{
    /// <summary> The read methods that look at the open level: the outline, the object queries, keyframes,
    /// events, resources and shapes. Every answer carries revision, session and scope. </summary>
    public sealed class AgentLevelReader
    {
        private readonly GameData _gameData;
        private readonly EditorAgentSession _session;
        private readonly GameResources _gameResources;

        public AgentLevelReader(GameData gameData, EditorAgentSession session, GameResources gameResources = null)
        {
            _gameData = gameData;
            _session = session;
            _gameResources = gameResources;
        }

        /// <summary> One handler by method name, JSON text in and out, so a test needs no Newtonsoft.
        /// </summary>
        public string CallJson(string method, string requestJson)
        {
            var parameters = string.IsNullOrWhiteSpace(requestJson) ? null : JToken.Parse(requestJson);
            var answer = method switch
            {
                AgentProtocol.Methods.LevelOutline =>
                    Handle<LevelOutlineRequest, AgentPagedResult>(parameters, Outline),
                AgentProtocol.Methods.ObjectQuery => Handle<ObjectQueryRequest, AgentPagedResult>(parameters, Query),
                AgentProtocol.Methods.ObjectGet => Handle<ObjectGetRequest, ObjectGetResult>(parameters, Get),
                AgentProtocol.Methods.KeysGet => Handle<KeysGetRequest, KeysGetResult>(parameters, Keys),
                AgentProtocol.Methods.LevelKeysGet =>
                    Handle<LevelKeysGetRequest, LevelKeysGetResult>(parameters, LevelKeys),
                AgentProtocol.Methods.EventsGet => Handle<EventsGetRequest, EventsGetResult>(parameters, Events),
                AgentProtocol.Methods.ResourcesList => Handle<ResourcesListRequest, AgentPagedResult>(parameters,
                    Resources),
                AgentProtocol.Methods.ShapesFind => Handle<ShapesFindRequest, AgentPagedResult>(parameters, Shapes),
                _ => throw new ArgumentException($"{method} is not a read method.", nameof(method)),
            };

            return answer.ToString(Formatting.None);
        }

        public UniTask<JToken> LevelOutline(JToken parameters, CancellationToken token)
            => UniTask.FromResult(Handle<LevelOutlineRequest, AgentPagedResult>(parameters, Outline));

        public UniTask<JToken> ObjectQuery(JToken parameters, CancellationToken token)
            => UniTask.FromResult(Handle<ObjectQueryRequest, AgentPagedResult>(parameters, Query));

        public UniTask<JToken> ObjectGet(JToken parameters, CancellationToken token)
            => UniTask.FromResult(Handle<ObjectGetRequest, ObjectGetResult>(parameters, Get));

        public UniTask<JToken> KeysGet(JToken parameters, CancellationToken token)
            => UniTask.FromResult(Handle<KeysGetRequest, KeysGetResult>(parameters, Keys));

        public UniTask<JToken> LevelKeysGet(JToken parameters, CancellationToken token)
            => UniTask.FromResult(Handle<LevelKeysGetRequest, LevelKeysGetResult>(parameters, LevelKeys));

        public UniTask<JToken> EventsGet(JToken parameters, CancellationToken token)
            => UniTask.FromResult(Handle<EventsGetRequest, EventsGetResult>(parameters, Events));

        public UniTask<JToken> ResourcesList(JToken parameters, CancellationToken token)
            => UniTask.FromResult(Handle<ResourcesListRequest, AgentPagedResult>(parameters, Resources));

        public UniTask<JToken> ShapesFind(JToken parameters, CancellationToken token)
            => UniTask.FromResult(Handle<ShapesFindRequest, AgentPagedResult>(parameters, Shapes));

        public AgentPagedResult Outline(LevelOutlineRequest request)
        {
            var (level, scope) = Open();

            var filter = ReadFilter(request.Type, request.Name, request.From, request.To, level, InTemplate);
            var start = ReadParent(scope, request.Parent);
            if (request.Depth is < 1)
                throw new AgentException(AgentErrorCode.InvalidParams, "depth must be at least 1.");

            var children = AgentObjectLines.BuildChildren(scope, out var roots);
            var cache = new Dictionary<ObjectId, FrameSpan>();
            var found = AgentObjectLines.Walk(scope, start, request.Depth, filter, children, roots, cache);

            AgentPaging.Window(request, found.Count, out var from, out var to);
            var result = new AgentPagedResult { Total = found.Count, Offset = from };

            for (var i = from; i < to; i++)
            {
                var (obj, depth) = found[i];
                result.Lines.Add(AgentObjectLines.Line(level, scope, obj, depth, KidsOf(children, obj), cache));
            }

            return AgentScope.Stamp(_gameData, _session, result);
        }

        public AgentPagedResult Query(ObjectQueryRequest request)
        {
            var (level, scope) = Open();
            var filter = ReadFilter(request.Type, request.Name, request.From, request.To, level, InTemplate);
            var parent = ReadParent(scope, request.Parent);

            var children = AgentObjectLines.BuildChildren(scope, out _);
            var cache = new Dictionary<ObjectId, FrameSpan>();
            var found = AgentObjectLines.Select(scope, parent, filter, children, cache);

            AgentPaging.Window(request, found.Count, out var from, out var to);
            var result = new AgentPagedResult { Total = found.Count, Offset = from };
            for (var i = from; i < to; i++)
                result.Lines.Add(AgentObjectLines.Line(level, scope, found[i], 0, KidsOf(children, found[i]), cache));

            return AgentScope.Stamp(_gameData, _session, result);
        }

        public ObjectGetResult Get(ObjectGetRequest request)
        {
            var (level, scope) = Open();
            if (request.Ids == null || request.Ids.Count == 0)
                throw new AgentException(AgentErrorCode.InvalidParams, "ids must name at least one object.");
            if (request.Ids.Count > AgentRules.MaxPageSize)
                throw new AgentException(AgentErrorCode.InvalidParams,
                    $"ids names {request.Ids.Count} objects; at most {AgentRules.MaxPageSize} per call.");

            var children = AgentObjectLines.BuildChildren(scope, out _);
            var cache = new Dictionary<ObjectId, FrameSpan>();
            var result = new ObjectGetResult();

            foreach (var id in request.Ids)
            {
                if (!scope.TryGetObject(new ObjectId(id), out var obj))
                {
                    (result.Missing ??= new List<int>()).Add(id);
                    continue;
                }

                result.Objects.Add(AgentObjectJson.Describe(level, scope, obj, KidsOf(children, obj), cache));
            }

            return AgentScope.Stamp(_gameData, _session, result);
        }

        public KeysGetResult Keys(KeysGetRequest request)
        {
            var (level, scope) = Open();

            if (!scope.TryGetObject(new ObjectId(request.Id), out var obj))
                throw new AgentException(AgentErrorCode.NotFound, $"There is no object #{request.Id}.");

            var time = AgentTimeContext.OfScope(level, InTemplate);
            var from = ReadTime(request.From, level, time, "from");
            var to = ReadTime(request.To, level, time, "to");

            var names = request.Tracks is { Count: > 0 } ? request.Tracks : ValidTracks(obj);
            var result = new KeysGetResult();

            foreach (var name in names)
            {
                if (!AgentKeyTracks.TryParse(name, out var track))
                    throw new AgentException(AgentErrorCode.InvalidParams,
                        $"\"{name}\" is not a track; use one of {string.Join(", ", AgentKeyTracks.Names)}.");

                var why = AgentKeyTracks.WhyNotOn(track, obj);
                if (why != null)
                    throw new AgentException(AgentErrorCode.InvalidParams, $"Track {name} on #{request.Id}: {why}");

                result.Tracks[name] = AgentObjectJson.Keys(obj, track, from, to, request, out var total);
                result.Totals[name] = total;

                // An empty track has nothing to copy a value from, so it shows the form instead.
                if (AgentKeyTracks.GetList(track, obj).Count == 0)
                    (result.Forms ??= new Dictionary<string, JToken>())[name] =
                        AgentKeyForms.OfObjectTrack(track, obj);
            }

            return AgentScope.Stamp(_gameData, _session, result);
        }

        public LevelKeysGetResult LevelKeys(LevelKeysGetRequest request)
        {
            var (level, _) = Open();
            if (!AgentLevelTracks.TryParseOwner(request.Owner, out var owner))
                throw new AgentException(AgentErrorCode.InvalidParams,
                    $"owner must be one of {string.Join(", ", AgentLevelTracks.Owners)}.");

            var time = AgentTimeContext.Of(level);
            var from = ReadTime(request.From, level, time, "from");
            var to = ReadTime(request.To, level, time, "to");

            var names = request.Tracks is { Count: > 0 } ? request.Tracks : AgentLevelTracks.NamesOf(owner).ToList();
            var result = new LevelKeysGetResult();

            foreach (var name in names)
            {
                if (!AgentLevelTracks.TryParse(owner, name, out var track))
                    throw new AgentException(AgentErrorCode.InvalidParams,
                        $"{owner} has no track \"{name}\"; use one of " +
                        $"{string.Join(", ", AgentLevelTracks.NamesOf(owner))}.");

                result.Tracks[name] = AgentObjectJson.LevelKeys(level, track, from, to, request, out var total);
                result.Totals[name] = total;
                result.Forms[name] = AgentKeyForms.OfLevelTrack(track);
            }

            return AgentScope.Stamp(_gameData, _session, result);
        }

        public EventsGetResult Events(EventsGetRequest request)
        {
            var (level, _) = Open();
            var kinds = request.Kinds is { Count: > 0 } ? request.Kinds : EventKinds.ToList();
            var result = new EventsGetResult();

            foreach (var kind in kinds)
            {
                var lines = kind?.ToLowerInvariant() switch
                {
                    EventMarkers => AgentEventLines.Markers(level),
                    EventBeats => AgentEventLines.Beats(level),
                    EventCheckpoints => AgentEventLines.Checkpoints(level),
                    EventAudio => AgentEventLines.Audio(level),
                    _ => throw new AgentException(AgentErrorCode.InvalidParams,
                        $"\"{kind}\" is not an event kind; use one of {string.Join(", ", EventKinds)}."),
                };

                AgentPaging.Window(request, lines.Count, out var from, out var to);
                result.Events[kind.ToLowerInvariant()] = lines.GetRange(from, to - from);
                result.Totals[kind.ToLowerInvariant()] = lines.Count;
            }

            return AgentScope.Stamp(_gameData, _session, result);
        }

        public AgentPagedResult Resources(ResourcesListRequest request)
        {
            var (level, _) = Open();
            var lines = AgentResourceLines.Of(level, request.Kind, _gameResources);
            if (lines == null)
                throw new AgentException(AgentErrorCode.InvalidParams,
                    $"\"{request.Kind}\" is not a resource kind; use one of " +
                    $"{string.Join(", ", AgentResourceLines.Kinds)}.");

            return AgentScope.Stamp(_gameData, _session, AgentPaging.Page(request, lines));
        }

        public AgentPagedResult Shapes(ShapesFindRequest request)
        {
            // The built-in catalog needs no level; the level's own shapes join it when one is open.
            var level = _gameData.ValidLevel ? _gameData.Level : null;
            var lines = AgentShapeLines.Find(level, request, out var error);
            if (error != null) throw new AgentException(AgentErrorCode.InvalidParams, error);

            return AgentScope.Stamp(_gameData, _session, AgentPaging.Page(request, lines));
        }

        private const string EventMarkers = "markers";
        private const string EventBeats = "beats";
        private const string EventCheckpoints = "checkpoints";
        private const string EventAudio = "audio";

        private static readonly string[] EventKinds = { EventMarkers, EventBeats, EventCheckpoints, EventAudio };

        private static JToken Handle<TRequest, TResult>(JToken parameters, Func<TRequest, TResult> read)
            where TRequest : new()
        {
            var request = AgentRequest.Read<TRequest>(parameters);
            return JObject.FromObject(read(request));
        }

        private (Level Level, IObjectScope Scope) Open()
        {
            if (!_gameData.ValidLevel || _gameData.ActiveObjectScope == null)
                throw new AgentException(AgentErrorCode.NoLevel, "The editor has no level open.");

            return (_gameData.Level, _gameData.ActiveObjectScope);
        }

        private bool InTemplate => _gameData.ActivePrefabId != null;

        private static ObjectFilter ReadFilter(string type, string name, JToken from, JToken to, Level level,
            bool inTemplate)
        {
            string canonical = null;
            if (type != null && !AgentObjectLines.TryParseType(type, out canonical))
                throw new AgentException(AgentErrorCode.InvalidParams,
                    $"\"{type}\" is not an object type; use one of {string.Join(", ", AgentObjectLines.TypeNames)}.");

            var time = from == null && to == null ? null : AgentTimeContext.OfScope(level, inTemplate);
            return new ObjectFilter(canonical, name, ReadTime(from, level, time, "from"),
                ReadTime(to, level, time, "to"));
        }

        private static int? ReadTime(JToken token, Level level, TimeAddressContext time, string field)
        {
            if (token == null || token.Type == JTokenType.Null) return null;
            if (TimeAddress.TryParseFrame(token, level.Settings.Fps, time, out var frame, out var error)) return frame;

            throw new AgentException(AgentErrorCode.InvalidParams, $"{field}: {error}");
        }

        private static ObjectId? ReadParent(IObjectScope scope, int? parent)
        {
            if (!parent.HasValue) return null;

            var id = new ObjectId(parent.Value);
            if (id == ObjectId.PrefabRoot && scope is Prefab) return null;
            if (scope.Objects.ContainsKey(id)) return id;

            throw new AgentException(AgentErrorCode.NotFound, $"There is no object #{parent.Value}.");
        }

        private static int KidsOf(Dictionary<ObjectId, List<RectObject>> children, RectObject obj)
            => children.TryGetValue(obj.ObjectId, out var list) ? list.Count : 0;

        private static List<string> ValidTracks(RectObject obj)
        {
            var names = new List<string>();
            foreach (var name in AgentKeyTracks.Names)
            {
                AgentKeyTracks.TryParse(name, out var track);
                if (AgentKeyTracks.WhyNotOn(track, obj) == null) names.Add(name);
            }

            return names;
        }
    }
}