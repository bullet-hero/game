using System;
using System.Collections.Generic;
using System.Threading;
using BH.GameEditor;
using BH.GameEditor.Agent;
using BH.GameEditor.Services;
using BH.SDK.Agent;
using BH.SDK.Agent.Messages;
using BH.SDK.Models;
using BH.SDK.Models.Enums.Meta;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;
using BH.Services.GameEditor.Agent.Read;
using BH.Services.GameEditor.Agent.Steps;
using BH.Services.GameEditor.Utils;
using BH.Services.GameEditor.Agent.Vision;
using BH.Services.Shared;
using BH.Services.Shared.Agent;
using BH.Services.Shared.Progress;
using BH.Shared.Logging;
using Cysharp.Threading.Tasks;
using Newtonsoft.Json.Linq;

namespace BH.Services.GameEditor.Agent.Music
{
    /// <summary> <c>beatgrid.propose</c> (segments from the analysis, nothing applied) and
    /// <c>beatgrid.apply</c> (one undo step through <see cref="BeatGridStep"/>s plus the AI flag). </summary>
    public sealed class AgentBeatgridHandlers
    {
        public const string DefaultCaption = "Beat grid";

        private readonly GameData _gameData;
        private readonly EditorAgentSession _session;
        private readonly AgentMusicHandlers _music;
        private readonly LevelEditor _editor;
        private readonly OperationPool _pool;
        private readonly IAgentWriteGate _gate;
        private readonly BusyGateService _busy;

        public AgentBeatgridHandlers(GameData gameData, EditorAgentSession session, AgentMusicHandlers music,
            LevelEditor editor, OperationPool pool, IAgentWriteGate gate, BusyGateService busy)
        {
            _gameData = gameData;
            _session = session;
            _music = music;
            _editor = editor;
            _pool = pool;
            _gate = gate;
            _busy = busy;
        }

        public async UniTask<JToken> Propose(JToken parameters, CancellationToken token)
        {
            var request = Read.AgentRequest.Read<BeatgridProposeRequest>(parameters);
            if (!_gameData.ValidLevel)
                throw new AgentException(AgentErrorCode.NoLevel, "The editor has no level open.");

            var level = _gameData.Level;
            var time = AgentTimeContext.Of(level);
            var heard = await _music.Hear(level, request.Resource, token);

            DefaultRange(level, heard, out var from, out var to);
            var window = false;
            if (request.From != null && request.From.Type != JTokenType.Null)
            {
                from = AgentVisionHandlers.ReadFrame(request.From, level, "from", time);
                window = true;
            }

            if (request.To != null && request.To.Type != JTokenType.Null)
            {
                to = AgentVisionHandlers.ReadFrame(request.To, level, "to", time, endInclusive: true);
                window = true;
            }
            if (to < from)
                throw new AgentException(AgentErrorCode.InvalidParams,
                    $"the range f{from}-f{to} is empty (to before from, or the clip ends before it starts).");

            var result = new BeatgridProposeResult { Confidence = Math.Round(heard.Analysis.Map.Tempo.Confidence, 3) };
            var segment = BeatGridProposal.Propose(heard.Analysis.Map, heard.Placement, from, to, result.Notes, window);
            if (segment != null)
            {
                var bpm = RoundedBpm(segment.BPM);
                if (bpm != segment.BPM)
                    result.Notes.Add(FormattableString.Invariant(
                        $"The tempo {segment.BPM:0.####} is within 0.01 % of {bpm}; proposed as {bpm}."));

                result.Segments.Add(new BeatgridSegment
                {
                    Start = segment.Span.StartFrame,
                    Duration = segment.Span.FrameDuration,
                    Bpm = bpm,
                    Offset = (float)Math.Round(
                        NormalizedOffset(segment.Offset, bpm, segment.BeatsPerBar, level.Settings.Fps), 3),
                    BeatsPerBar = segment.BeatsPerBar,
                });

                foreach (var existing in level.Game.Events.Beats)
                    if (existing.Span.Overlaps(segment.Span))
                        result.Notes.Add($"Applying it cuts or removes the existing segment " +
                                         $"f{existing.Span.StartFrame}+{existing.Span.FrameDuration}.");
            }

            return JObject.FromObject(AgentScope.Stamp(_gameData, _session, result));
        }

        public UniTask<JToken> Apply(JToken parameters, CancellationToken token)
        {
            var request = Read.AgentRequest.Read<BeatgridApplyRequest>(parameters);
            AgentWriteGuards.Check(_gameData, _editor, _gate, _session, request.ExpectedRevision);
            AgentWriteGuards.RefuseInPrefabMode(_gameData);
            AgentWriteGuards.RefuseWhenBusy(_busy);

            var level = _gameData.Level;
            var steps = BuildSteps(request.Segments, level);
            if (_gameData.MetaInfo.Meta.LevelAiGenerated != AiGeneration.Yes) steps.Add(new AiGeneratedStep());

            var context = new AgentStepContext(_pool);
            var caption = string.IsNullOrWhiteSpace(request.Caption) ? DefaultCaption : request.Caption;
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
                    BHLogger.LogError<AgentBeatgridHandlers>($"beatgrid.apply failed: {exception}");
                    throw new AgentException(AgentErrorCode.Internal, $"{exception.GetType().Name}: {exception.Message}");
                }
            }

            if (!applied)
            {
                if (context.FailureIndex < 0)
                    throw new AgentException(AgentErrorCode.Locked, "The editor is read-only right now.");

                throw new AgentException(AgentErrorCode.Refused,
                    $"segments[{context.FailureIndex}] was refused: {context.FailureReason} Nothing was changed.",
                    new AgentErrorData { Index = context.FailureIndex, Reason = context.FailureReason });
            }

            var result = new BeatgridApplyResult
            {
                Lines = AgentEventLines.Beats(level),
                Warnings = new List<string>(context.Warnings),
            };

            return UniTask.FromResult<JToken>(JObject.FromObject(AgentScope.Stamp(_gameData, _session, result)));
        }

        /// <summary> One step per segment, in the request's order: spans read as time addresses, checked for
        /// overlapping one another. </summary>
        public static List<IAgentStep> BuildSteps(IReadOnlyList<BeatgridSegment> segments, Level level)
        {
            if (segments == null || segments.Count == 0)
                throw new AgentException(AgentErrorCode.InvalidParams, "segments must hold at least one segment.");
            if (segments.Count > LevelRules.MaxBeatEvents)
                throw new AgentException(AgentErrorCode.InvalidParams,
                    $"segments holds {segments.Count}; a level holds at most {LevelRules.MaxBeatEvents}.");

            var framerate = level.Settings.Fps;
            var time = AgentTimeContext.Of(level);
            var steps = new List<IAgentStep>(segments.Count + 1);
            var spans = new List<FrameSpan>(segments.Count);

            for (var i = 0; i < segments.Count; i++)
            {
                var segment = segments[i] ?? throw new AgentException(AgentErrorCode.InvalidParams, $"segments[{i}] is empty.");
                if (!TimeAddress.TryParseFrame(segment.Start, framerate, time, out var start, out var error)
                    || !TimeAddress.TryParseDuration(segment.Duration, framerate, time, start, out var duration,
                        out error))
                    throw new AgentException(AgentErrorCode.InvalidParams, $"segments[{i}]: {error}");

                var span = new FrameSpan(start, duration);
                for (var j = 0; j < spans.Count; j++)
                    if (spans[j].Overlaps(span))
                        throw new AgentException(AgentErrorCode.InvalidParams,
                            $"segments[{i}] {span} overlaps segments[{j}] {spans[j]}; segments may not overlap.");

                var step = new BeatGridStep
                {
                    Span = span,
                    Bpm = segment.Bpm,
                    Offset = NormalizedOffset(segment.Offset, segment.Bpm, segment.BeatsPerBar, framerate),
                    BeatsPerBar = segment.BeatsPerBar,
                };
                if (!step.Validate(level, out error))
                    throw new AgentException(AgentErrorCode.InvalidParams, $"segments[{i}]: {error}");

                spans.Add(span);
                steps.Add(step);
            }

            return steps;
        }

        /// <summary> A downbeat offset folded into one bar, [0, bar): the same grid, one canonical number.
        /// </summary>
        public static float NormalizedOffset(float offset, float bpm, int beatsPerBar, int framerate)
        {
            if (bpm <= 0f || beatsPerBar <= 0 || framerate <= 0) return offset;

            var bar = beatsPerBar * 60.0 * framerate / bpm;
            var folded = offset % bar;
            if (folded < 0) folded += bar;
            return (float)folded;
        }

        /// <summary> A tempo within <see cref="BpmSnapShare"/> of a whole number (at least 0.01), as that
        /// number: an analysed 166.999 means 167, 150.0103 means 150. </summary>
        public static float RoundedBpm(float bpm)
        {
            var whole = (float)Math.Round(bpm);
            return Math.Abs(bpm - whole) < Math.Max(0.01f, whole * BpmSnapShare) ? whole : bpm;
        }

        /// <summary> The share of a tempo it may sit off a whole number and still be read as it: 0.01 %.
        /// </summary>
        public const float BpmSnapShare = 1e-4f;

        /// <summary> Where a proposal goes by default: from the clip's first frame on the timeline to its
        /// last, inside the track's span and the level. </summary>
        internal static void DefaultRange(Level level, AgentHeardAudio heard, out int from, out int to)
        {
            var placement = heard.Placement;
            var last = AgentVisionHandlers.LastFrame(level);
            from = Math.Max(FrameRules.MinFrame, placement.FrameOf(0));
            from = Math.Max(from, placement.StartFrame);

            to = Math.Min(last, placement.FrameOf(heard.Analysis.Map.DurationSeconds) - 1);
            if (placement.EndFrame.HasValue) to = Math.Min(to, placement.EndFrame.Value - 1);
        }
    }
}
