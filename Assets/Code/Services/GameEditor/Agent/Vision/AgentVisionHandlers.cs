using System;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using BH.Core.Utils;
using BH.SDK.Agent;
using BH.SDK.Agent.Imaging;
using BH.SDK.Agent.Messages;
using BH.SDK.Models;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;
using BH.SDK.Utils;
using BH.Services.GameEditor.Agent.Music;
using BH.Services.GameEditor.Agent.Read;
using BH.Services.Shared;
using BH.Services.Shared.Agent;
using Cysharp.Threading.Tasks;
using Newtonsoft.Json.Linq;
using Unity.Mathematics;

namespace BH.Services.GameEditor.Agent.Vision
{
    // The probed frame is the LEVEL's (Prefab Mode keeps the level's LevelState), so the reads that
    // address objects or show a frame refuse a template scope rather than mix two id spaces.

    /// <summary> The vision reads: a schematic of any frame, per-frame counts, where objects are, why one is
    /// not drawn, and the shape atlas. None of them moves the playhead or writes anything. </summary>
    public sealed class AgentVisionHandlers
    {
        private readonly GameData _gameData;
        private readonly EditorAgentSession _session;
        private readonly AgentFrameProbe _probe;
        private readonly SchematicRenderer _renderer;
        private readonly ExplainService _explain;
        private readonly ShapesAtlas _atlas;
        private readonly AgentBridgeService _bridge;

        public AgentVisionHandlers(GameData gameData, EditorAgentSession session, AgentFrameProbe probe,
            SchematicRenderer renderer, ExplainService explain, ShapesAtlas atlas, AgentBridgeService bridge)
        {
            _gameData = gameData;
            _session = session;
            _probe = probe;
            _renderer = renderer;
            _explain = explain;
            _atlas = atlas;
            _bridge = bridge;
        }

        public UniTask<JToken> ViewSchematic(JToken parameters, CancellationToken token)
            => UniTask.FromResult(Handle<ViewSchematicRequest, ViewSchematicResult>(parameters, Schematic));

        public UniTask<JToken> FrameStats(JToken parameters, CancellationToken token)
            => UniTask.FromResult(Handle<FrameStatsRequest, FrameStatsResult>(parameters, Stats));

        public UniTask<JToken> CursorResolve(JToken parameters, CancellationToken token)
            => UniTask.FromResult(Handle<CursorResolveRequest, CursorResolveResult>(parameters, Cursor));

        public UniTask<JToken> ObjectExplain(JToken parameters, CancellationToken token)
            => UniTask.FromResult(Handle<ObjectExplainRequest, ObjectExplainResult>(parameters, Explain));

        public UniTask<JToken> ShapesAtlasPage(JToken parameters, CancellationToken token)
            => UniTask.FromResult(Handle<ShapesAtlasRequest, ShapesAtlasResult>(parameters, Atlas));

        public ViewSchematicResult Schematic(ViewSchematicRequest request)
        {
            var (level, _) = OpenFrame();
            var frame = ReadFrame(request.Frame, level, "frame", AgentTimeContext.Of(level));

            float2 min, max;
            if (request.Region != null)
            {
                var region = request.Region;
                if (!(region.Width > 0f) || !(region.Height > 0f) || float.IsInfinity(region.Width)
                    || float.IsInfinity(region.Height) || float.IsNaN(region.X) || float.IsNaN(region.Y))
                    throw new AgentException(AgentErrorCode.InvalidParams,
                        "region needs a finite x and y and a positive width and height, in world units.");

                min = new float2(region.X, region.Y);
                max = min + new float2(region.Width, region.Height);
            }
            else
            {
                _renderer.CameraBounds(frame, out min, out max);
                if (!(max.x - min.x > 0f) || !(max.y - min.y > 0f))
                    throw new AgentException(AgentErrorCode.InvalidParams,
                        $"the camera rect has no area at frame {frame}; give a region.");
            }

            var side = AgentVisionMath.LongestSide(request.Size, MaxImageSide);
            var view = SchematicView.Fit(min.x, min.y, max.x - min.x, max.y - min.y, side);
            var image = _renderer.Render(frame, view, request.Labels ?? true);

            var result = new ViewSchematicResult
            {
                Frame = frame,
                Region = new AgentRegion { X = view.MinX, Y = view.MinY, Width = view.Width, Height = view.Height },
                Shapes = image.Shapes,
                Colliders = image.Colliders,
                Labels = image.Labels,
                Png = Convert.ToBase64String(PngEncoder.Encode(image.Raster)),
                Width = image.Raster.Width,
                Height = image.Raster.Height,
                Legend = SchematicLegend(frame, image),
            };

            return AgentScope.Stamp(_gameData, _session, result);
        }

        public FrameStatsResult Stats(FrameStatsRequest request)
        {
            var (level, _) = OpenFrame();
            var last = LastFrame(level);
            var time = AgentTimeContext.Of(level);

            var from = request.From == null ? FrameRules.MinFrame : ReadFrame(request.From, level, "from", time);
            var to = last;
            string note = null;
            if (request.To != null)
            {
                to = ReadTime(request.To, level, "to", time);
                if (to > last)
                {
                    note = $"to {to} is past the level's last frame; stopped at {last}.";
                    to = last;
                }
            }

            if (to < from)
                throw new AgentException(AgentErrorCode.InvalidParams, $"to ({to}) is before from ({from}).");

            var step = 1;
            if (request.Step != null && !TimeAddress.TryParseDuration(request.Step, level.Settings.Fps, time, from,
                    out step, out var error))
                throw new AgentException(AgentErrorCode.InvalidParams, $"step: {error}");

            var frames = AgentVisionMath.SampleFrames(from, to, step, AgentRules.MaxFrameStatsSamples,
                out var usedStep);
            if (usedStep != step)
                note = Join(note, $"step {step} would take more than {AgentRules.MaxFrameStatsSamples} samples; " +
                                  $"widened to {usedStep}.");

            var result = new FrameStatsResult { From = from, To = to, Step = usedStep, Note = note };
            foreach (var frame in frames)
            {
                var sample = _renderer.Measure(frame);
                result.Lines.Add(string.Format(CultureInfo.InvariantCulture,
                    "f{0} active:{1} shapes:{2} colliders:{3} hazard:{4:0.#}%",
                    sample.Frame, sample.Active, sample.Shapes, sample.Colliders, sample.HazardPercent));
            }

            return AgentScope.Stamp(_gameData, _session, result);
        }

        public CursorResolveResult Cursor(CursorResolveRequest request)
        {
            var (level, scope) = OpenFrame();
            if (request.Ids == null || request.Ids.Count == 0)
                throw new AgentException(AgentErrorCode.InvalidParams, "ids must name at least one object.");
            if (request.Ids.Count > AgentRules.MaxPageSize)
                throw new AgentException(AgentErrorCode.InvalidParams,
                    $"ids names {request.Ids.Count} objects; at most {AgentRules.MaxPageSize} per call.");

            var frame = ReadFrame(request.Frame, level, "frame", AgentTimeContext.Of(level));
            _probe.Build(frame);
            ref var built = ref _probe.Frame;

            var cache = new Dictionary<ObjectId, FrameSpan>();
            var result = new CursorResolveResult { Frame = frame };
            Span<float2> corners = stackalloc float2[4];

            foreach (var id in request.Ids)
            {
                if (!scope.TryGetObject(new ObjectId(id), out var obj))
                {
                    (result.Missing ??= new List<int>()).Add(id);
                    continue;
                }

                var cursor = new AgentCursor
                {
                    Id = id,
                    Type = AgentObjectLines.TypeOf(obj),
                    Layer = LayerMath.GetGlobalLayer(obj, scope),
                    Start = obj.Span.StartFrame,
                    Duration = obj.Span.FrameDuration,
                    Active = ActiveMath.IsActiveInHierarchy(obj, scope),
                };

                if (FrameSpanFitMath.TryResolve(scope, obj.ObjectId, cache, out var resolved))
                {
                    cursor.ResolvedStart = resolved.StartFrame;
                    cursor.ResolvedDuration = resolved.FrameDuration;
                    cursor.Plays = resolved.Contains(frame);
                }

                if (built.FrameIds.Id2Index.TryGetValue(obj.ObjectId, out var index))
                {
                    var transform = built.FrameInstances.GlobalTransforms[index];
                    AgentVisionMath.Corners(transform, corners);

                    cursor.InFrame = true;
                    cursor.Corners = new List<AgentPoint>(4);
                    foreach (var corner in corners) cursor.Corners.Add(Point(corner));
                    cursor.Center = Point(transform.GetCenterPoint());
                    cursor.Pivot = Point(transform.position);
                    cursor.Size = Point(transform.FullSize);
                    cursor.Rotation = transform.rotation;
                    cursor.RotationDegrees = math.degrees(transform.rotation);
                }

                result.Objects.Add(cursor);
            }

            return AgentScope.Stamp(_gameData, _session, result);
        }

        public ObjectExplainResult Explain(ObjectExplainRequest request)
        {
            var (level, scope) = OpenFrame();
            var frame = ReadFrame(request.Frame, level, "frame", AgentTimeContext.Of(level));
            if (!scope.TryGetObject(new ObjectId(request.Id), out var obj))
                throw new AgentException(AgentErrorCode.NotFound, $"There is no object #{request.Id}.");

            var verdict = AgentExplainRules.Decide(_explain.Gather(scope, obj, frame,
                id => ExplainService.FillsRect(level, id)));
            var result = new ObjectExplainResult
            {
                Id = request.Id,
                Frame = frame,
                Reason = verdict.Reason,
                Detail = verdict.Detail,
                Drawn = verdict.Reason == AgentExplainReason.Drawn,
            };

            return AgentScope.Stamp(_gameData, _session, result);
        }

        public ShapesAtlasResult Atlas(ShapesAtlasRequest request)
        {
            if (!_gameData.ValidLevel || !_gameData.LevelState.Initialized)
                throw new AgentException(AgentErrorCode.NoLevel, "The editor has no level open.");

            return AgentScope.Stamp(_gameData, _session, _atlas.Render(request, MaxImageSide));
        }

        private int MaxImageSide => _bridge.Settings.MaxImageSide;

        private static JToken Handle<TRequest, TResult>(JToken parameters, Func<TRequest, TResult> read)
            where TRequest : new()
        {
            var request = Read.AgentRequest.Read<TRequest>(parameters);
            return JObject.FromObject(read(request));
        }

        private (Level Level, IObjectScope Scope) OpenFrame()
        {
            if (!_gameData.ValidLevel || _gameData.ActiveObjectScope == null || !_gameData.LevelState.Initialized)
                throw new AgentException(AgentErrorCode.NoLevel, "The editor has no level open.");

            if (_gameData.ActivePrefabId != null)
                throw new AgentException(AgentErrorCode.PrefabMode,
                    "The vision reads look at the level's frame, not a template; call prefab_mode_exit first.");

            return (_gameData.Level, _gameData.ActiveObjectScope);
        }

        internal static int LastFrame(Level level) => Math.Max(FrameRules.MinFrame,
            FrameRules.LastFrameOf(level.Settings.FrameDuration));

        /// <summary> A required time no later than the level's last frame; <paramref name="time"/> is the
        /// level's <see cref="AgentTimeContext"/>, built once per call. </summary>
        // endInclusive: the end of a range. A frame ("120", "f:120", "bar:17-1f") is its last cell; an instant
        // ("s:45", "bar:12", "marker:drop") ends the range, so its last cell is the frame before - which is
        // also why the level's end boundary ("s:60" in a 60 s level) means its last frame.
        internal static int ReadFrame(JToken token, Level level, string field, TimeAddressContext time,
            bool endInclusive = false)
        {
            if (token == null || token.Type == JTokenType.Null)
                throw new AgentException(AgentErrorCode.InvalidParams, $"{field} is required.");

            var frame = ReadTime(token, level, field, time);
            var last = LastFrame(level);
            if (endInclusive && IsInstant(token) && frame > FrameRules.MinFrame) frame--;
            if (endInclusive && frame == last + 1) return last;
            if (frame > last)
                throw new AgentException(AgentErrorCode.InvalidParams,
                    $"{field}: frame {frame} is past the level's last frame ({last}).");

            return frame;
        }

        /// <summary> Whether a time names an instant (seconds, a bar, a beat, a marker) rather than a frame:
        /// a number, <c>f:N</c> and any address moved by whole frames (<c>bar:17-1f</c>) are frames. </summary>
        public static bool IsInstant(JToken token)
            => token != null && token.Type == JTokenType.String && IsInstantAddress(token.Value<string>());

        /// <summary> <see cref="IsInstant"/> over the address text. </summary>
        public static bool IsInstantAddress(string address)
        {
            var text = address?.Trim();
            if (string.IsNullOrEmpty(text) || char.IsDigit(text[0])) return false;
            if (text.StartsWith(TimeAddress.FramePrefix, StringComparison.OrdinalIgnoreCase)) return false;
            return !Regex.IsMatch(text, @"[+-]\s*\d+\s*f\s*$", RegexOptions.IgnoreCase);
        }

        internal static int ReadTime(JToken token, Level level, string field, TimeAddressContext time)
        {
            if (TimeAddress.TryParseFrame(token, level.Settings.Fps, time, out var frame, out var error)) return frame;
            throw new AgentException(AgentErrorCode.InvalidParams, $"{field}: {error}");
        }

        private static string SchematicLegend(int frame, SchematicImage image)
        {
            var view = image.View;
            var labels = image.LabelsSkipped > 0
                ? $"{image.Labels} labels, {image.LabelsSkipped} more not drawn (crowded: pass a smaller region)"
                : $"{image.Labels} labels";

            return string.Format(CultureInfo.InvariantCulture,
                "frame {0}; world x {1:0.##}..{2:0.##}, y {3:0.##}..{4:0.##} at {5}x{6} px, y up. " +
                "{7} shapes in view filled with their mean colour at 3/4 alpha in draw order (the upper of two " +
                "overlapping shapes dominates); {8} colliders in view outlined red (hazards); " +
                "yellow = camera rect; #n = object id at its rect centre ({9}). Texts and effects are not drawn.",
                frame, view.MinX, view.MinX + view.Width, view.MinY, view.MinY + view.Height,
                view.PixelWidth, view.PixelHeight, image.Shapes, image.Colliders, labels);
        }

        private static AgentPoint Point(float2 value) => new(value.x, value.y);

        private static string Join(string first, string second) => first == null ? second : first + " " + second;
    }
}