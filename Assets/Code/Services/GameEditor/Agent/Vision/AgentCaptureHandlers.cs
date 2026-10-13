using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using BH.SDK.Agent;
using BH.SDK.Agent.Imaging;
using BH.SDK.Agent.Messages;
using BH.SDK.Models;
using BH.SDK.Models.Resources;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Primitives.Resources;
using BH.SDK.Rules;
using BH.Core.Services;
using BH.Services.GameEditor.Agent.Music;
using BH.Services.GameEditor.Agent.Read;
using BH.Services.Shared;
using BH.Services.Shared.Agent;
using Cysharp.Threading.Tasks;
using Newtonsoft.Json.Linq;
using Unity.Mathematics;

namespace BH.Services.GameEditor.Agent.Vision
{
    /// <summary> The methods that take the shared playhead: <c>view.capture</c>, <c>view.filmstrip</c>,
    /// <c>playhead.get</c> and <c>playhead.set</c>. Each refuses while the author is busy. </summary>
    public sealed class AgentCaptureHandlers
    {
        private static readonly Pixel SheetBackground = new(24, 24, 28, 255);
        private static readonly Pixel LabelColor = new(255, 255, 255, 255);

        private readonly GameData _gameData;
        private readonly EditorAgentSession _session;
        private readonly AgentCaptureService _capture;
        private readonly AgentPresence _presence;
        private readonly UserActivityMonitor _activity;
        private readonly AgentBridgeService _bridge;
        private readonly AgentFrameProbe _probe;
        private readonly RegistryManager _registry;

        public AgentCaptureHandlers(GameData gameData, EditorAgentSession session, AgentCaptureService capture,
            AgentPresence presence, UserActivityMonitor activity, AgentBridgeService bridge,
            AgentFrameProbe probe = null, RegistryManager registry = null)
        {
            _probe = probe;
            _registry = registry;
            _gameData = gameData;
            _session = session;
            _capture = capture;
            _presence = presence;
            _activity = activity;
            _bridge = bridge;
        }

        public async UniTask<JToken> ViewCapture(JToken parameters, CancellationToken token)
        {
            var request = Read.AgentRequest.Read<ViewCaptureRequest>(parameters);
            var level = OpenLevel(refuseTemplate: true);
            var frame = AgentVisionHandlers.ReadFrame(request.Frame, level, "frame", AgentTimeContext.Of(level));
            _capture.CheckIdle();

            float4? region = null;
            if (request.Region != null)
            {
                var r = request.Region;
                if (!(r.Width > 0f) || !(r.Height > 0f) || float.IsInfinity(r.Width) || float.IsInfinity(r.Height)
                    || float.IsNaN(r.X) || float.IsNaN(r.Y))
                    throw new AgentException(AgentErrorCode.InvalidParams,
                        "region needs a finite x and y and a positive width and height, in world units.");
                region = new float4(r.X, r.Y, r.Width, r.Height);
            }

            var settings = _bridge.Settings;
            var side = AgentVisionMath.LongestSide(request.Size, settings.MaxImageSide);
            var aspect = region.HasValue ? region.Value.z / region.Value.w : _capture.CameraAspect;
            AgentCaptureMath.ImageSize(side, aspect, out var width, out var height);

            AgentCaptureRun run;
            using (_presence.BeginWork($"capture f{frame}"))
                run = await _capture.CaptureAsync(new[] { frame }, width, height, settings.PlayheadAfterCapture, token,
                    region);

            var image = run.Images[0];
            var playhead = _capture.PlayheadFrame;
            var comparison = request.Compare is { } compareId
                ? CompareWith(compareId, frame, region, image)
                : (AgentCaptureMath.Comparison?)null;
            var result = new ViewCaptureResult
            {
                Frame = frame,
                Playhead = playhead,
                Png = Convert.ToBase64String(PngEncoder.Encode(image)),
                Width = image.Width,
                Height = image.Height,
                Legend = (region.HasValue
                             ? RegionLegend(frame, region.Value, image.Width, image.Height)
                             : $"frame {frame} rendered through the level camera at {image.Width}x{image.Height} px, " +
                               "as the player sees it (black bars where the camera's aspect differs); ") +
                         $"editor overlays hidden. {PlayheadNote(run.Outcome, playhead)}{CapNote(request.Size, side)}" +
                         CompareNote(request.Compare, comparison),
            };
            if (comparison is { } c)
            {
                result.CompareMean = c.Mean;
                result.CompareOver = c.Over;
                result.ComparePixels = c.Pixels;
            }

            return JObject.FromObject(AgentScope.Stamp(_gameData, _session, result));
        }

        private static string CompareNote(int? id, AgentCaptureMath.Comparison? comparison)
            => comparison is not { } c
                ? ""
                : c.Pixels == 0
                    ? $" compare #{id}: its quad covers no pixel of this capture."
                    : FormattableString.Invariant(
                        $" compare #{id}: mean difference {c.Mean:P1}; {c.Over:P1} of the {c.Pixels} pixels its ") +
                      $"quad covers differ by over {AgentCaptureMath.CompareThreshold:P0} and are tinted magenta.";

        // The reference is read back from the GPU, so a texture that is not CPU-readable compares too.
        private AgentCaptureMath.Comparison CompareWith(int id, int frame, float4? region, Raster image)
        {
            var scope = _gameData.Level.Game;
            if (!scope.Objects.TryGetValue(new ObjectId(id), out var obj))
                throw new AgentException(AgentErrorCode.NotFound, $"compare: there is no object #{id}.");
            if (obj is not ShapeObject shape || shape.TextureResourceId.value == TextureResourceId.NullValue
                || _registry == null
                || !_registry.Textures.TryGetTexture(shape.TextureResourceId, out var texture) || texture == null)
                throw new AgentException(AgentErrorCode.InvalidParams,
                    $"compare: #{id} is no shape with a loaded texture; give the reference quad's id.");
            if (_probe == null)
                throw new AgentException(AgentErrorCode.Internal, "compare: no frame probe in this scope.");

            _probe.Build(frame);
            ref var built = ref _probe.Frame;
            if (!built.FrameIds.Id2Index.TryGetValue(obj.ObjectId, out var index))
                throw new AgentException(AgentErrorCode.InvalidParams,
                    $"compare: #{id} does not play at frame {frame}.");

            Span<float2> corners = stackalloc float2[4];
            AgentVisionMath.Corners(built.FrameInstances.GlobalTransforms[index], corners);
            var view = region ?? CameraView(ref built);
            return AgentCaptureMath.Compare(image, view, corners, ReadBack(texture));
        }

        private static float4 CameraView(ref BH.GamePlayer.LevelFrameState built)
        {
            Span<float2> corners = stackalloc float2[4];
            AgentVisionMath.Corners(built.FrameInstances.CameraTransform, corners);
            AgentVisionMath.Bounds(corners, out var min, out var max);
            return new float4(min, max - min);
        }

        private static Raster ReadBack(UnityEngine.Texture texture)
        {
            var scale = Math.Min(1f, 2048f / Math.Max(texture.width, texture.height));
            var width = Math.Max(1, (int)(texture.width * scale));
            var height = Math.Max(1, (int)(texture.height * scale));
            var target = UnityEngine.RenderTexture.GetTemporary(width, height, 0, UnityEngine.RenderTextureFormat.ARGB32);
            var previous = UnityEngine.RenderTexture.active;
            var copy = new UnityEngine.Texture2D(width, height, UnityEngine.TextureFormat.RGBA32, false);
            try
            {
                UnityEngine.Graphics.Blit(texture, target);
                UnityEngine.RenderTexture.active = target;
                copy.ReadPixels(new UnityEngine.Rect(0, 0, width, height), 0, 0);
                copy.Apply();
                return new Raster(width, height,
                    AgentCaptureMath.FlipRows(copy.GetRawTextureData<byte>().ToArray(), width, height));
            }
            finally
            {
                UnityEngine.RenderTexture.active = previous;
                UnityEngine.RenderTexture.ReleaseTemporary(target);
                UnityEngine.Object.Destroy(copy);
            }
        }

        private static string RegionLegend(int frame, float4 region, int width, int height)
            => FormattableString.Invariant($"frame {frame}, world x {region.x}..{region.x + region.z}, ") +
               FormattableString.Invariant($"y {region.y}..{region.y + region.w}, rendered at {width}x{height} px ") +
               "(a close look; the player sees the level camera's view); ";

        public async UniTask<JToken> ViewFilmstrip(JToken parameters, CancellationToken token)
        {
            var request = Read.AgentRequest.Read<ViewFilmstripRequest>(parameters);
            var level = OpenLevel(refuseTemplate: true);
            var frames = FilmstripFrames(request, level, out var note);
            _capture.CheckIdle();

            var settings = _bridge.Settings;
            var side = AgentVisionMath.LongestSide(request.Size, settings.MaxImageSide);
            AgentCaptureMath.SheetCell(frames.Count, side, _capture.CameraAspect, out var columns, out var width,
                out var height);

            AgentCaptureRun run;
            using (_presence.BeginWork($"filmstrip of {frames.Count} frames"))
                run = await _capture.CaptureAsync(frames, width, height, settings.PlayheadAfterCapture, token);

            var grid = AgentTimeContext.Grid(level);
            var labels = new List<string>(frames.Count);
            foreach (var frame in frames) labels.Add(FrameLabel(frame, grid));
            var sheet = ContactSheet.Compose(run.Images, labels, columns, SheetBackground, LabelColor);

            var playhead = _capture.PlayheadFrame;
            var result = new ViewFilmstripResult
            {
                Frames = frames,
                Columns = columns,
                Playhead = playhead,
                Note = note,
                Png = Convert.ToBase64String(PngEncoder.Encode(sheet)),
                Width = sheet.Width,
                Height = sheet.Height,
                Legend = $"{frames.Count} frames rendered through the level camera, {width}x{height} px each, " +
                         $"{columns} per row in reading order, the frame (and bar.beat on the beat grid) written " +
                         "under each; editor overlays " +
                         $"hidden. {PlayheadNote(run.Outcome, playhead)}",
            };

            return JObject.FromObject(AgentScope.Stamp(_gameData, _session, result));
        }

        public UniTask<JToken> PlayheadGet(JToken parameters, CancellationToken token)
        {
            OpenLevel(refuseTemplate: false);
            return UniTask.FromResult<JToken>(JObject.FromObject(Playhead()));
        }

        public UniTask<JToken> PlayheadSet(JToken parameters, CancellationToken token)
        {
            var request = Read.AgentRequest.Read<PlayheadSetRequest>(parameters);
            var level = OpenLevel(refuseTemplate: false);
            var frame = AgentVisionHandlers.ReadFrame(request.Frame, level, "frame", AgentTimeContext.Of(level));

            _capture.Seek(frame);
            return UniTask.FromResult<JToken>(JObject.FromObject(Playhead()));
        }

        public UniTask<JToken> PlaybackSet(JToken parameters, CancellationToken token)
        {
            var request = Read.AgentRequest.Read<PlaybackSetRequest>(parameters);
            var level = OpenLevel(refuseTemplate: false);
            int? frame = request.Frame == null || request.Frame.Type == JTokenType.Null
                ? null
                : AgentVisionHandlers.ReadFrame(request.Frame, level, "frame", AgentTimeContext.Of(level));

            _capture.SetPlayback(request.Playing, frame);
            return UniTask.FromResult<JToken>(JObject.FromObject(Playhead()));
        }

        /// <summary> The frames a filmstrip request names: its explicit list, or a range spread evenly.
        /// </summary>
        public static List<int> FilmstripFrames(ViewFilmstripRequest request, Level level, out string note)
        {
            note = null;
            var frames = new List<int>();
            var time = AgentTimeContext.Of(level);

            if (request.Frames != null && request.Frames.Count > 0)
            {
                if (request.From != null || request.To != null || request.Count != null)
                    throw new AgentException(AgentErrorCode.InvalidParams,
                        "give either frames, or from and to with an optional count - not both.");

                if (request.Frames.Count > AgentRules.MaxFilmstripFrames)
                    throw new AgentException(AgentErrorCode.InvalidParams,
                        $"frames names {request.Frames.Count} frames; at most {AgentRules.MaxFilmstripFrames}.");

                for (var i = 0; i < request.Frames.Count; i++)
                    frames.Add(AgentVisionHandlers.ReadFrame(request.Frames[i], level, $"frames[{i}]", time));

                return frames;
            }

            var last = AgentVisionHandlers.LastFrame(level);
            var from = request.From == null
                ? FrameRules.MinFrame
                : AgentVisionHandlers.ReadFrame(request.From, level, "from", time);
            var to = request.To == null
                ? last
                : AgentVisionHandlers.ReadFrame(request.To, level, "to", time, endInclusive: true);
            if (to < from)
                throw new AgentException(AgentErrorCode.InvalidParams, $"to ({to}) is before from ({from}).");

            var count = request.Count ?? AgentRules.DefaultFilmstripFrames;
            if (count < 1)
                throw new AgentException(AgentErrorCode.InvalidParams, "count must be at least 1.");

            if (count > AgentRules.MaxFilmstripFrames)
            {
                note = $"count {count} is over the limit; took {AgentRules.MaxFilmstripFrames}.";
                count = AgentRules.MaxFilmstripFrames;
            }

            frames = AgentCaptureMath.SpreadFrames(from, to, count);
            if (frames.Count < count)
            {
                var shorter = $"the range holds {frames.Count} distinct frames, not {count}.";
                note = note == null ? shorter : note + " " + shorter;
            }

            return frames;
        }

        /// <summary> <c>f1840</c>, or <c>f1840 17.3</c> where the beat grid covers the frame. </summary>
        public static string FrameLabel(int frame, MusicGrid grid)
        {
            var label = "f" + frame.ToString(CultureInfo.InvariantCulture);
            return grid != null && grid.TryPositionOf(frame, out var position, out _)
                ? label + " " + position
                : label;
        }

        private static string CapNote(int? asked, int side)
            => asked.HasValue && asked.Value > side
                ? $" size {asked.Value} is over the image limit (MCP settings); capped at {side}."
                : string.Empty;

        private PlayheadResult Playhead() => AgentScope.Stamp(_gameData, _session, new PlayheadResult
        {
            Frame = _capture.PlayheadFrame,
            Playing = _capture.Playing,
            AuthorBusy = _activity.IsAuthorBusy,
        });

        private Level OpenLevel(bool refuseTemplate)
        {
            if (!_gameData.ValidLevel || !_gameData.LevelState.Initialized)
                throw new AgentException(AgentErrorCode.NoLevel, "The editor has no level open.");

            if (refuseTemplate && _gameData.ActivePrefabId != null)
                throw new AgentException(AgentErrorCode.PrefabMode,
                    "A capture shows the level's frame, not a template; call prefab_mode_exit first.");

            return _gameData.Level;
        }

        private static string PlayheadNote(AgentPlayheadOutcome outcome, int playhead) => outcome switch
        {
            AgentPlayheadOutcome.Returned => $"The playhead went back to frame {playhead}.",
            AgentPlayheadOutcome.FollowedAi => $"The playhead stays on frame {playhead}, paused.",
            _ => $"The playhead is on frame {playhead}.",
        };
    }
}
