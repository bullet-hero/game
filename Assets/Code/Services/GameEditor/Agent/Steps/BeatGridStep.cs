using System.Collections.Generic;
using BH.Core;
using BH.GameEditor.Agent;
using BH.GameEditor.Base;
using BH.GameEditor.Operations.Beat;
using BH.SDK.Models;
using BH.SDK.Models.Events;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;
using BH.SDK.Utils;

namespace BH.Services.GameEditor.Agent.Steps
{
    // Room is made with the Beat window's own operations. A segment cut on its START is split there first
    // (OpLevelBeatSplit keeps the grid in place), since a span edit alone slides the grid with its start.

    /// <summary> <c>beatgrid.apply</c>, one segment: trims, splits or removes the existing segments it
    /// overlaps, then adds it. A refused add fails the whole batch. </summary>
    public sealed class BeatGridStep : AgentStep
    {
        public FrameSpan Span;
        public float Bpm;
        public float Offset;
        public int BeatsPerBar;

        public override string Verb => "beatgrid";

        public override bool TryPrepare(AgentStepContext ctx, Level level, LevelMeta meta, ref LevelState state,
            List<LevelEditorOperation> children, out string error)
        {
            if (RefuseInTemplate(ctx, Verb, out error)) return false;
            if (!Validate(level, out error)) return false;

            var offset = ClampFloat(ctx, "offset", Offset, LevelRules.MinBeatOffset, LevelRules.MaxBeatOffset);
            var beats = level.Game.Events.Beats;
            var count = beats.Count;
            var start = Span.StartFrame;
            var end = Span.EndFrame;

            // Copied: the children below edit the list only once they run, after this loop.
            foreach (var existing in beats.ToArray())
            {
                var span = existing.Span;
                if (span.StartFrame >= end || start >= span.EndFrame) continue;

                var cutsStart = span.StartFrame < start;
                var cutsEnd = span.EndFrame > end;
                if (cutsEnd && !TrySplit(ctx, children, span, end, ref count, out error)) return false;

                if (cutsStart)
                {
                    var trim = ctx.Pool.Get<OpLevelBeatSpan>();
                    trim.Init(span.StartFrame, new FrameSpan(span.StartFrame, start - span.StartFrame));
                    children.Add(trim);
                    ctx.Warn(cutsEnd
                        ? $"beat segment {Describe(span)} was split around the new one; both parts keep their grid."
                        : $"beat segment {Describe(span)} now ends at f{start - 1}.");
                    continue;
                }

                var remove = ctx.Pool.Get<OpLevelBeatRemove>();
                remove.Init(span.StartFrame);
                children.Add(remove);
                count--;
                ctx.Warn(cutsEnd
                    ? $"beat segment {Describe(span)} now starts at f{end}; its grid stays where it was."
                    : $"beat segment {Describe(span)} was removed: the new one covers it.");
            }

            if (count >= LevelRules.MaxBeatEvents)
            {
                error = $"the level would hold more than {LevelRules.MaxBeatEvents} beat segments.";
                return false;
            }

            var add = ctx.Pool.Get<OpLevelBeatAdd>();
            add.Init(Span, Bpm, offset, BeatsPerBar);
            children.Add(add);
            return true;
        }

        /// <summary> The checks that need no operation: a span inside the frame range, a tempo that makes a
        /// grid, beats per bar in range. </summary>
        public bool Validate(Level level, out string error)
        {
            error = null;
            if (Span.StartFrame < FrameRules.MinFrame || Span.FrameDuration < FrameRules.MinFrameDuration)
                error = $"the span {Span} must start at frame {FrameRules.MinFrame} or later and cover a frame.";
            else if (Span.IsAnchoredStart || Span.IsAnchoredEnd)
                error = "a beat segment has no parent, so its span takes no anchors.";
            else if (Bpm < LevelRules.MinBpm || Bpm > LevelRules.MaxBpm || float.IsNaN(Bpm))
                error = $"bpm {Bpm} is outside {LevelRules.MinBpm}-{LevelRules.MaxBpm}.";
            else if (BeatsPerBar < LevelRules.MinBeatsPerBar || BeatsPerBar > LevelRules.MaxBeatsPerBar)
                error =
                    $"beatsPerBar {BeatsPerBar} is outside {LevelRules.MinBeatsPerBar}-{LevelRules.MaxBeatsPerBar}.";
            else if (!BeatMath.IsUsable(new BeatSegment { Span = Span, BPM = Bpm }, level.Settings.Fps))
                error = $"bpm {Bpm} is too fast to draw a grid at {level.Settings.Fps} fps.";
            else if (float.IsNaN(Offset) || float.IsInfinity(Offset))
                error = "offset must be a finite number of frames.";

            return error == null;
        }

        // A split adds a segment; it says nothing when the level is full, so the count is checked here.
        private static bool TrySplit(AgentStepContext ctx, List<LevelEditorOperation> children, FrameSpan span,
            int cut, ref int count, out string error)
        {
            error = null;
            if (count >= LevelRules.MaxBeatEvents)
            {
                error = $"making room would split {Describe(span)}, and the level already holds " +
                        $"{LevelRules.MaxBeatEvents} beat segments.";
                return false;
            }

            var split = ctx.Pool.Get<OpLevelBeatSplit>();
            split.Init(span.StartFrame, cut);
            children.Add(split);
            count++;
            return true;
        }

        private static string Describe(FrameSpan span) => $"f{span.StartFrame}+{span.FrameDuration}";
    }
}