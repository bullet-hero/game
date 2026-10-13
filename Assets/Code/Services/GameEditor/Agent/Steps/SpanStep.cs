using System.Collections.Generic;
using BH.Core;
using BH.GameEditor.Agent;
using BH.GameEditor.Base;
using BH.GameEditor.Operations.Objects;
using BH.SDK.Models;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;

namespace BH.Services.GameEditor.Agent.Steps
{
    /// <summary> <c>span</c>: the authored lifetime. What is not given stays as it is - except that an edge
    /// given a number without an anchor flag is unanchored, or the number would not play. </summary>
    public sealed class SpanStep : AgentStep
    {
        public AgentObjectRef Target;
        public int? Start;
        public int? Duration;
        public bool? AnchorStart;
        public bool? AnchorEnd;

        /// <summary> With no <see cref="Duration"/>, a moved start keeps the end where it was. </summary>
        public bool KeepEnd;

        /// <summary> Applies only inside a template, where a root object is the template root's child and is
        /// born spanning all of it. </summary>
        public bool TemplateOnly;

        public override string Verb => "span";

        public override bool TryPrepare(AgentStepContext ctx, Level level, LevelMeta meta, ref LevelState state,
            List<LevelEditorOperation> children, out string error)
        {
            if (!ctx.TryResolveObject(Target, out var id, out var obj, out error)) return false;
            if (TemplateOnly && ctx.Scope is not BH.SDK.Models.Objects.Prefab) return true;

            if (RefuseRoot(id, Target, "span", out error)) return false;

            var current = obj.Span;
            var start = Start.HasValue
                ? Clamp(ctx, "start", Start.Value, FrameRules.MinFrame, FrameRules.MaxFrame)
                : current.StartFrame;
            var duration = Duration.HasValue
                ? Clamp(ctx, "duration", Duration.Value, FrameRules.MinFrameDuration, FrameRules.MaxFrameDuration)
                : KeepEnd
                    ? System.Math.Max(FrameRules.MinFrameDuration, current.EndFrame - start)
                    : current.FrameDuration;

            var anchors = FrameAnchor.None;
            if (AnchorStart ?? (!Start.HasValue && current.IsAnchoredStart)) anchors |= FrameAnchor.Start;
            if (AnchorEnd ?? (!Duration.HasValue && current.IsAnchoredEnd)) anchors |= FrameAnchor.End;

            var operation = ctx.Pool.Get<OpLevelObjectSpan>();
            operation.Init(id, new FrameSpan(start, duration, anchors));
            children.Add(operation);
            ctx.Touch(id);
            ctx.MarkLane(id);
            return true;
        }
    }
}