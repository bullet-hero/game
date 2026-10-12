using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Threading;
using BH.Core.Utils;
using BH.SDK.Agent;
using BH.SDK.Agent.Imaging;
using BH.SDK.Agent.Messages;
using BH.SDK.Models;
using BH.SDK.Models.Events;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Primitives.Resources;
using BH.SDK.Rules;
using BH.SDK.Services.AudioAnalysis;
using BH.Services.GameEditor.Agent.Read;
using BH.Services.GameEditor.Agent.Vision;
using BH.Services.Shared;
using BH.Services.Shared.Agent;
using Cysharp.Threading.Tasks;
using Newtonsoft.Json.Linq;

namespace BH.Services.GameEditor.Agent.Music
{
    /// <summary> The music reads and <c>music.play</c>: what the analysis heard, per-bar rows, the strip, a
    /// time resolved, starts off the beat grid, and a range played for the author. </summary>
    public sealed class AgentMusicHandlers
    {
        public const string ByBar = "bar";
        public const string ByBeat = "beat";

        /// <summary> Below this a clip holds too few beats for its tempo to mean anything. </summary>
        public const double ShortClipSeconds = 4.0;

        private readonly GameData _gameData;
        private readonly EditorAgentSession _session;
        private readonly AudioAnalysisService _analysis;
        private readonly AgentCaptureService _capture;
        private readonly AgentPresence _presence;
        private readonly AgentBridgeService _bridge;

        public AgentMusicHandlers(GameData gameData, EditorAgentSession session, AudioAnalysisService analysis,
            AgentCaptureService capture, AgentPresence presence, AgentBridgeService bridge)
        {
            _gameData = gameData;
            _session = session;
            _analysis = analysis;
            _capture = capture;
            _presence = presence;
            _bridge = bridge;
        }

        public async UniTask<JToken> Analyze(JToken parameters, CancellationToken token)
        {
            var request = Read.AgentRequest.Read<MusicAnalyzeRequest>(parameters);
            var level = OpenLevel(refuseTemplate: false);
            var heard = await Hear(level, request.Resource, token);
            var map = heard.Analysis.Map;
            var placement = heard.Placement;
            var grid = AgentTimeContext.Grid(level);

            var result = new MusicAnalyzeResult
            {
                Resource = heard.Analysis.Resource.value,
                Placement = placement.Description,
                DurationSeconds = Math.Round(map.DurationSeconds, 3),
                Bpm = Math.Round(placement.LevelBpm(map.Tempo.Bpm), 3),
                PhaseFrame = placement.FrameOf(map.Tempo.PhaseSeconds),
                Confidence = Math.Round(map.Tempo.Confidence, 3),
                Ambiguity = Math.Round(map.Tempo.Ambiguity, 3),
                DriftMs = Math.Round(map.Tempo.DriftMs, 1),
                BeatsPerBar = map.BeatsPerBar,
                DownbeatFrame = placement.FrameOf(map.Downbeat.Seconds),
                DownbeatConfidence = Math.Round(map.Downbeat.Confidence, 3),
                Cached = heard.Analysis.Cached,
                Notes = new List<string>(map.Notes),
            };

            // A few beats are too few to tell a tempo from noise; a sound effect is not music.
            if (map.DurationSeconds < ShortClipSeconds)
                result.Notes.Insert(0, FormattableString.Invariant($"The clip lasts {map.DurationSeconds:0.###} s, ") +
                                       "too short to measure a tempo: the bpm, phase and sections here mean nothing.");

            result.Onsets["low"] = map.Onsets.Low.Count;
            result.Onsets["mid"] = map.Onsets.Mid.Count;
            result.Onsets["high"] = map.Onsets.High.Count;

            foreach (var section in map.Sections)
            {
                var start = placement.FrameOf(section.StartSeconds);
                var end = placement.FrameOf(section.EndSeconds);
                result.Sections.Add(new MusicSection
                {
                    Letter = section.Letter,
                    Energy = section.Energy,
                    Start = start,
                    Duration = Math.Max(1, end - start),
                    Bar = grid.TryPositionOf(start, out var position, out _) ? position.ToString() : null,
                    Bands = $"L{Scale(section.Low)} M{Scale(section.Mid)} H{Scale(section.High)}",
                });
            }

            // The analysis hears the whole clip; the level may stop it earlier.
            var clipNote = ClipEndNote(placement.FrameOf(map.DurationSeconds), level.Settings.FrameDuration);
            if (clipNote != null) result.Notes.Add(clipNote);

            return JObject.FromObject(AgentScope.Stamp(_gameData, _session, result));
        }

        /// <summary> The note for a clip that outlasts the level, or null. <paramref name="clipEnd"/> is the
        /// frame holding the clip's end time, a boundary like the level's own end, so an exact fit is silent.
        /// </summary>
        public static string ClipEndNote(int clipEnd, int frameDuration)
        {
            if (clipEnd <= FrameRules.EndBoundaryOf(frameDuration)) return null;
            return
                $"The clip runs to f{clipEnd - 1}, past the level's last frame f{FrameRules.LastFrameOf(frameDuration)}; " +
                "what is described after it is never heard in the level (setting duration lengthens it).";
        }

        public async UniTask<JToken> Table(JToken parameters, CancellationToken token)
        {
            var request = Read.AgentRequest.Read<MusicTableRequest>(parameters);
            var level = OpenLevel(refuseTemplate: false);
            var time = AgentTimeContext.Of(level);
            Range(request.From, request.To, level, time, out var from, out var to);

            var by = string.IsNullOrWhiteSpace(request.By) ? ByBar : request.By.Trim().ToLowerInvariant();
            if (by != ByBar && by != ByBeat)
                throw new AgentException(AgentErrorCode.InvalidParams,
                    $"by is \"{ByBar}\" or \"{ByBeat}\", not \"{by}\".");

            var heard = await Hear(level, request.Resource, token);
            var grid = GridOrProposal(level, time, heard, out var levelGrid);
            var rows = MusicTable.Rows(heard.Analysis.Map, heard.Placement, grid, from, to, by == ByBeat);

            AgentPaging.Window(request, rows.Count, out var first, out var end);
            var result = new MusicTableResult
            {
                Total = rows.Count,
                Offset = first,
                Lines = rows.GetRange(first, end - first),
                Grid = levelGrid ? AgentScope.Level : "analysis",
                Legend = MusicTable.Legend + (levelGrid
                    ? " Rows follow the level's beat grid."
                    : " The level has no beat grid, so rows follow the analysed tempo (beatgrid_propose)."),
            };

            return JObject.FromObject(AgentScope.Stamp(_gameData, _session, result));
        }

        public async UniTask<JToken> Strip(JToken parameters, CancellationToken token)
        {
            var request = Read.AgentRequest.Read<MusicStripRequest>(parameters);
            var level = OpenLevel(refuseTemplate: false);
            var time = AgentTimeContext.Of(level);
            Range(request.From, request.To, level, time, out var from, out var to);

            var heard = await Hear(level, request.Resource, token);
            var grid = GridOrProposal(level, time, heard, out var levelGrid);
            var width = AgentVisionMath.LongestSide(request.Size, _bridge.Settings.MaxImageSide);

            var markers = new List<int>();
            foreach (var marker in level.Game.Events.Markers) markers.Add(marker.Frame);

            var image = MusicStrip.Render(heard.Analysis.Map, heard.Placement, grid, from, to, width, markers,
                HazardStarts(level));
            var result = new MusicStripResult
            {
                From = from,
                To = to,
                Png = Convert.ToBase64String(PngEncoder.Encode(image)),
                Width = image.Width,
                Height = image.Height,
                Legend = MusicStrip.Legend(from, to, image.Width, levelGrid),
            };

            return JObject.FromObject(AgentScope.Stamp(_gameData, _session, result));
        }

        public UniTask<JToken> Resolve(JToken parameters, CancellationToken token)
        {
            var request = Read.AgentRequest.Read<MusicResolveRequest>(parameters);
            var level = OpenLevel(refuseTemplate: false);
            var time = AgentTimeContext.Of(level);
            if (request.Time == null || request.Time.Type == JTokenType.Null)
                throw new AgentException(AgentErrorCode.InvalidParams, "time is required.");

            var frame = AgentVisionHandlers.ReadTime(request.Time, level, "time", time);
            var result = ResolveFrame(level, time.Grid, frame);
            return UniTask.FromResult<JToken>(JObject.FromObject(AgentScope.Stamp(_gameData, _session, result)));
        }

        /// <summary> What <c>music.resolve</c> answers for a frame. The end boundary is answered with a note,
        /// not refused: every <c>to</c> reads it as the last frame. </summary>
        public static MusicResolveResult ResolveFrame(Level level, MusicGrid grid, int frame)
        {
            var last = AgentVisionHandlers.LastFrame(level);
            if (frame > last + 1)
                throw new AgentException(AgentErrorCode.InvalidParams,
                    $"time: frame {frame} is past the level's last frame ({last}).");

            var result = new MusicResolveResult
            {
                Frame = frame,
                Seconds = Math.Round((frame - FrameRules.MinFrame) / (double)level.Settings.Fps, 4),
            };

            if (frame == last + 1)
                result.Note = $"The level's end boundary, one past its last frame f{last}: as a range end (to) " +
                              $"it means f{last}; as one frame (a start, a capture) it lies past the level.";
            else if (grid.TryPositionOf(frame, out var position, out var why))
            {
                result.Bar = position.ToString();
                result.Beat = Math.Round(position.GlobalBeat, 3);
            }
            else result.Note = why;

            return result;
        }

        public UniTask<JToken> Check(JToken parameters, CancellationToken token)
        {
            var request = Read.AgentRequest.Read<MusicCheckRequest>(parameters);
            var level = OpenLevel(refuseTemplate: true);
            var time = AgentTimeContext.Of(level);
            if (!time.HasGrid)
                throw new AgentException(AgentErrorCode.InvalidParams,
                    "The level has no beat grid to check against; beatgrid_propose and beatgrid_apply make one.");

            var tolerance = request.Tolerance ?? AgentRules.DefaultBeatTolerance;
            if (tolerance < 0)
                throw new AgentException(AgentErrorCode.InvalidParams, "tolerance is a number of frames, 0 or more.");

            Range(request.From, request.To, level, time, out var from, out var to);
            var lines = MusicCheck.Lines(_gameData.ActiveObjectScope, time.Grid, from, to, tolerance,
                out var checkedFrames, out var outside);

            AgentPaging.Window(request, lines.Count, out var first, out var end);
            var result = new MusicCheckResult
            {
                Total = lines.Count,
                Offset = first,
                Lines = lines.GetRange(first, end - first),
                Tolerance = tolerance,
                Checked = checkedFrames,
                OutsideGrid = outside,
            };

            return UniTask.FromResult<JToken>(JObject.FromObject(AgentScope.Stamp(_gameData, _session, result)));
        }

        public async UniTask<JToken> Play(JToken parameters, CancellationToken token)
        {
            var request = Read.AgentRequest.Read<MusicPlayRequest>(parameters);
            var level = OpenLevel(refuseTemplate: true);
            var time = AgentTimeContext.Of(level);
            var from = AgentVisionHandlers.ReadFrame(request.From, level, "from", time);
            var to = AgentVisionHandlers.ReadFrame(request.To, level, "to", time, endInclusive: true);
            if (to < from)
                throw new AgentException(AgentErrorCode.InvalidParams, $"to ({to}) is before from ({from}).");

            if (_capture.AudioMuted)
                throw new AgentException(AgentErrorCode.Refused,
                    "The editor's audio is muted, so the author would hear nothing; ask them to unmute it first.",
                    new AgentErrorData { Reason = "muted" });

            var seconds = (to - from + 1) / (double)level.Settings.Fps;
            if (seconds > AgentRules.MaxPlaySeconds)
                throw new AgentException(AgentErrorCode.InvalidParams,
                    $"f{from}-f{to} is {to - from + 1} frames, " +
                    $"{seconds.ToString("0.###", CultureInfo.InvariantCulture)} s, longer than " +
                    $"{AgentRules.MaxPlaySeconds} s; play it in parts.");

            _capture.CheckIdle();
            var clock = Stopwatch.StartNew();
            AgentPlayheadOutcome outcome;
            using (_presence.BeginWork($"playing f{from}-f{to}"))
                outcome = await _capture.PlayAsync(from, to, _bridge.Settings.PlayheadAfterCapture, token);

            var playhead = _capture.PlayheadFrame;
            var note = outcome == AgentPlayheadOutcome.Returned
                ? $"Played; the playhead went back to frame {playhead}."
                : $"Played; the playhead stays on frame {playhead}, paused.";

            var result = new MusicPlayResult
            {
                From = from,
                To = to,
                Seconds = Math.Round(clock.Elapsed.TotalSeconds, 2),
                Playhead = playhead,
                Note = note,
            };

            return JObject.FromObject(AgentScope.Stamp(_gameData, _session, result));
        }

        /// <summary> The analysed clip and where it sits; the resource defaults to the level's first track's.
        /// </summary>
        internal async UniTask<AgentHeardAudio> Hear(Level level, int? resourceId, CancellationToken token)
        {
            var resource = resourceId.HasValue
                ? new AudioResourceId(resourceId.Value)
                : AgentAudioPlacement.MainResource(level);
            if (resource.value == AudioResourceId.NullValue)
                throw new AgentException(AgentErrorCode.InvalidParams,
                    "The level has no audio track with a resource; give resource (resources_list kind audios).");

            var placement = AgentAudioPlacement.Of(level, resource, out var error);
            if (placement == null) throw new AgentException(AgentErrorCode.InvalidParams, error);

            AgentAudioAnalysis analysis;
            using (_presence.BeginWork("listening to audio " + resource.value))
                analysis = await _analysis.AnalyzeAsync(resource, token);

            return new AgentHeardAudio(analysis, placement);
        }

        /// <summary> The level's grid, or - when it has none - one segment of the analysed tempo over the
        /// clip, as <c>beatgrid.propose</c> would make it. </summary>
        internal static MusicGrid GridOrProposal(Level level, TimeAddressContext time, AgentHeardAudio heard,
            out bool levelGrid)
        {
            levelGrid = time.HasGrid;
            if (levelGrid) return time.Grid;

            AgentBeatgridHandlers.DefaultRange(level, heard, out var from, out var to);
            var segment = to >= from
                ? BeatGridProposal.Propose(heard.Analysis.Map, heard.Placement, from, to,
                    new List<string>())
                : null;
            if (segment == null)
                throw new AgentException(AgentErrorCode.InvalidParams,
                    "The level has no beat grid and the analysis found no tempo to stand in for one.");

            return new MusicGrid(new List<BeatSegment> { segment }, level.Settings.Fps);
        }

        /// <summary> A from/to pair, each optional (the level's first and last frame). </summary>
        internal static void Range(JToken fromToken, JToken toToken, Level level, TimeAddressContext time,
            out int from, out int to)
        {
            from = fromToken == null || fromToken.Type == JTokenType.Null
                ? FrameRules.MinFrame
                : AgentVisionHandlers.ReadFrame(fromToken, level, "from", time);
            to = toToken == null || toToken.Type == JTokenType.Null
                ? AgentVisionHandlers.LastFrame(level)
                : AgentVisionHandlers.ReadFrame(toToken, level, "to", time, endInclusive: true);

            if (to < from)
                throw new AgentException(AgentErrorCode.InvalidParams, $"to ({to}) is before from ({from}).");
        }

        private List<int> HazardStarts(Level level)
        {
            var starts = new List<int>();
            var scope = level.Game;
            var cache = new Dictionary<ObjectId, FrameSpan>();
            foreach (var obj in scope.Objects.Values)
                if (obj is ShapeObject shape && shape.ColliderId != ShapeId.Null
                                             && FrameSpanFitMath.TryResolve(scope, obj.ObjectId, cache,
                                                 out var resolved))
                    starts.Add(resolved.StartFrame);

            return starts;
        }

        private Level OpenLevel(bool refuseTemplate)
        {
            if (!_gameData.ValidLevel || _gameData.ActiveObjectScope == null)
                throw new AgentException(AgentErrorCode.NoLevel, "The editor has no level open.");

            if (refuseTemplate && _gameData.ActivePrefabId != null)
                throw new AgentException(AgentErrorCode.PrefabMode,
                    "This works on the level's own timeline, not a template's; call prefab_mode_exit first.");

            return _gameData.Level;
        }

        private static int Scale(int value) => Math.Min(9, value * 10 / 256);
    }

    /// <summary> An analysed clip and where it sits on the level's timeline. </summary>
    public sealed class AgentHeardAudio
    {
        public AgentAudioAnalysis Analysis { get; }
        public AgentAudioPlacement Placement { get; }

        public AgentHeardAudio(AgentAudioAnalysis analysis, AgentAudioPlacement placement)
        {
            Analysis = analysis;
            Placement = placement;
        }
    }
}