using System.Collections.Generic;
using BH.Core;
using BH.Core.Services;
using BH.Core.Utils;
using BH.GameEditor.Agent;
using BH.GameEditor.Base;
using BH.GameEditor.Operations;
using BH.SDK.Models;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;
using BH.SDK.Utils;
using BH.Shared.Utils;

namespace BH.Services.GameEditor.Agent.Steps
{
    /// <summary> What <c>create</c> can make. </summary>
    public enum AgentObjectKind
    {
        Rect,
        Shape,
        Text,
        Effect,
        Prefab,
    }

    /// <summary> <c>create</c>: one object, named by a <c>$ref</c> for the steps after it. Only the creation
    /// itself - name, layer, span and shape are steps of their own on the same ref. </summary>
    public sealed class CreateStep : AgentStep
    {
        public AgentObjectKind Kind;
        public string Ref;
        public bool HasParent;
        public AgentObjectRef Parent;
        public int Start;

        /// <summary> Whether the op named a duration; without one a root takes the editor's default. </summary>
        public bool DurationGiven;

        /// <summary> The template a <see cref="AgentObjectKind.Prefab"/> placement points at. </summary>
        public PrefabId Template;

        /// <summary> The ref of a <c>prefab_pack</c> earlier in the batch, whose template the placement points at
        /// instead of <see cref="Template"/>. </summary>
        public string TemplateRef;

        public override string Verb => "create";

        public override bool TryPrepare(AgentStepContext ctx, Level level, LevelMeta meta, ref LevelState state,
            List<LevelEditorOperation> children, out string error)
        {
            error = null;
            if (ctx.IsRefDefined(Ref))
            {
                error = $"{Ref} is already used by an earlier create.";
                return false;
            }

            var parentId = ObjectId.Null;
            if (HasParent && !ctx.TryResolveObject(Parent, out parentId, out _, out error)) return false;

            if (HierarchyMath.WouldExceedDepth(ctx.Scope, parentId, 0))
            {
                error = $"under {Parent} the hierarchy would be deeper than {LevelRules.MaxObjectDepth}.";
                return false;
            }

            if (Kind == AgentObjectKind.Prefab)
            {
                if (TemplateRef != null && !ctx.TryResolvePrefabRef(TemplateRef, out Template))
                {
                    error = $"{TemplateRef} names no prefab_pack earlier in this batch.";
                    return false;
                }

                if (!level.Resources.Prefabs.ContainsKey(Template))
                {
                    error = $"there is no prefab {Template.value}; resources_list prefabs prints them.";
                    return false;
                }

                if (PrefabMaterializer.WouldCreateCycle((ctx.Scope as Prefab)?.PrefabId, Template, level))
                {
                    error = $"prefab {Template.value} placed here would make a template place itself.";
                    return false;
                }
            }

            var remaining = ctx.PlannedCreates - ctx.AppliedCreates;
            if (!ctx.Counter.CanMintObjectIds(remaining < 1 ? 1 : remaining))
            {
                error = "this scope has run out of object ids.";
                return false;
            }

            if (ctx.Scope.Objects.Count >= LevelRules.MaxObjects)
            {
                error = $"the level already holds {LevelRules.MaxObjects} objects.";
                return false;
            }

            var start = Clamp(ctx, "start", Start, FrameRules.MinFrame, FrameRules.MaxFrame);

            // The operation fits a new span into the scope, so a start past the end would land, squeezed,
            // on the last frame.
            var last = FrameRules.LastFrameOf(ScopeDuration(ctx, level));
            if (start > last)
            {
                error = $"start f{start} is past the {ScopeName(ctx)}'s last frame f{last}; lengthen it first " +
                        "(setting duration) or start earlier.";
                return false;
            }

            children.Add(Rent(ctx, start, parentId));
            return true;
        }

        public override void Applied(AgentStepContext ctx, IReadOnlyList<LevelEditorOperation> children)
        {
            var id = ((ICreateObjectOperation)children[0]).CreatedObjectId;
            ctx.TryDefineRef(Ref, id);
            ctx.Touch(id);
            ctx.AppliedCreates++;

            if (DurationGiven || HasParent || Kind == AgentObjectKind.Prefab) return;
            if (!ctx.Scope.TryGetObject(id, out var obj) || obj == null) return;

            var wanted = FrameUtils.ToFrameCount(CreateObjectOperation<RectObject>.SecondsExists, ctx.Framerate);
            if (obj.Span.FrameDuration < wanted)
                ctx.Warn($"{Ref} (#{id.value}) lasts {obj.Span.FrameDuration} frames, not the default {wanted}: " +
                         $"it was cut to end with the {ScopeName(ctx)}.");
        }

        private static int ScopeDuration(AgentStepContext ctx, Level level)
            => ctx.Scope is Prefab template ? template.Root.Span.FrameDuration : level.Settings.FrameDuration;

        private static string ScopeName(AgentStepContext ctx) => ctx.Scope is Prefab ? "template" : "level";

        private LevelEditorOperation Rent(AgentStepContext ctx, int start, ObjectId parentId)
        {
            switch (Kind)
            {
                case AgentObjectKind.Shape:
                    var shape = ctx.Pool.Get<OpLevelCreateShapeObject>();
                    shape.Init(start, parentId);
                    return shape;
                case AgentObjectKind.Text:
                    var text = ctx.Pool.Get<OpLevelCreateTextObject>();
                    text.Init(start, parentId);
                    return text;
                case AgentObjectKind.Prefab:
                    var prefab = ctx.Pool.Get<OpLevelCreatePrefabObject>();
                    prefab.Init(start, parentId, Template);
                    return prefab;
                case AgentObjectKind.Effect:
                    var effect = ctx.Pool.Get<OpLevelCreateEffectObject>();
                    effect.Init(start, parentId);
                    return effect;
                default:
                    var rect = ctx.Pool.Get<OpLevelCreateRectObject>();
                    rect.Init(start, parentId);
                    return rect;
            }
        }
    }
}