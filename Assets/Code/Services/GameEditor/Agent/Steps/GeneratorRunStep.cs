using System;
using System.Collections.Generic;
using BH.Core;
using BH.Core.Utils;
using BH.GameEditor.Agent;
using BH.GameEditor.Base;
using BH.GameEditor.Operations;
using BH.SDK.Generators;
using BH.SDK.Models;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;
using BH.Services.GameEditor.Services;

namespace BH.Services.GameEditor.Agent.Steps
{
    // Mirrors what GeneratorsView does before OpRunGenerator.Init: the external inputs are filled, the
    // estimate gates the run, and a dangerous configuration needs an explicit yes.

    /// <summary> <c>generator.run</c> as a batch step, so the run and the AI flag share one undo step. </summary>
    public sealed class GeneratorRunStep : AgentStep
    {
        /// <summary> What the step says when it refused the run itself. </summary>
        public const string StepVerb = "generator";

        public IScopeGenerator Generator;
        public object Parameters;
        public int Start;
        public int End;
        public int ParentId;
        public int Layer = ValueRules.DefaultLayer;

        /// <summary> Whether the caller named the layer; a content run without one takes the first free
        /// layer over its window, as <c>create</c> does, rather than piling onto layer 0. </summary>
        public bool LayerGiven;
        public uint Seed;
        public int[] Selection = Array.Empty<int>();
        public string GroupName;
        public bool SplitLayers;
        public bool ConfirmDangerous;
        public GeneratorExternalInputsService Inputs;

        /// <summary> The ids the run created, set once it has been applied. </summary>
        public int[] CreatedIds = Array.Empty<int>();

        public override string Verb => StepVerb;

        public override bool TryPrepare(AgentStepContext ctx, Level level, LevelMeta meta, ref LevelState state,
            List<LevelEditorOperation> children, out string error)
        {
            error = null;
            var requirements = Generator.Requirements;

            if (requirements.HasFlag(GeneratorRequirements.LevelScope) && ctx.Scope is Prefab)
            {
                error = $"{Generator.NameKey} edits the level, not a template; call prefab_mode_exit first.";
                return false;
            }

            var parent = ObjectId.Null;
            if (ParentId != 0 && !ctx.TryResolveObject(AgentObjectRef.OfId(ParentId), out parent, out _, out error))
            {
                error = "parent: " + error;
                return false;
            }

            var selection = new ObjectId[Selection.Length];
            for (var i = 0; i < Selection.Length; i++)
            {
                if (!ctx.TryResolveObject(AgentObjectRef.OfId(Selection[i]), out selection[i], out _, out error))
                {
                    error = "selection: " + error;
                    return false;
                }
            }

            if (requirements.HasFlag(GeneratorRequirements.Selection) && selection.Length == 0)
            {
                error = $"{Generator.NameKey} works on objects: pass their ids as selection.";
                return false;
            }

            var span = ClampWindow(ctx, level, out var start, out var end);
            var layer = Layer < ValueRules.MinLayer ? ValueRules.MinLayer
                : Layer > ValueRules.MaxLayer ? ValueRules.MaxLayer : Layer;
            if (layer != Layer)
                ctx.Warn($"layer: {Layer} -> {layer} (allowed {ValueRules.MinLayer} to {ValueRules.MaxLayer}).");

            var content = Generator.Kind == GeneratorKind.Content;
            if (content && !LayerGiven)
                layer = LayerMath.GetGlobalLayer(parent, ctx.Scope)
                        + LayerMath.FindFirstFreeLayer(ctx.Scope, ValueRules.DefaultLayer, parent, span);

            var group = content && !string.IsNullOrWhiteSpace(GroupName) ? GroupName : null;
            var split = content && SplitLayers;
            if (!content && (!string.IsNullOrWhiteSpace(GroupName) || SplitLayers))
                ctx.Warn("groupName and splitLayers apply to content generators only and were ignored.");

            Inputs?.Fill(Parameters);

            var generatorContext = ctx.Scope == level.Game
                ? new GeneratorContext(level, span, parent, layer, Seed, selection, group, split)
                : new GeneratorContext(ctx.Scope, ctx.Counter, level.Settings, level.Resources, span, parent, layer,
                    Seed, selection, group, split);

            GeneratorCost cost;
            try
            {
                cost = Generator.Estimate(generatorContext, Parameters);
            }
            catch (Exception exception)
            {
                error = $"{Generator.NameKey} could not size its run: {exception.Message}";
                return false;
            }

            if (ctx.Scope.Objects.Count + cost.Objects > LevelRules.MaxObjects)
            {
                error = $"{Generator.NameKey} would create {cost.Objects} objects, past the {LevelRules.MaxObjects} " +
                        "a scope holds.";
                return false;
            }

            if (cost.Objects == 0 && cost.Keyframes == 0 && cost.Resources == 0 && !Generator.AllowsEmptyRun)
            {
                error = GeneratorExternalInputsService.NeedsExternalInput(Generator)
                    ? $"{Generator.NameKey} found no input in this window: name the audio, texture or beats it " +
                      "reads, and check the level has them."
                    : $"{Generator.NameKey} would produce nothing with these parameters in this window.";
                return false;
            }

            if (!ConfirmDangerous && Generator.IsDangerous(generatorContext, Parameters))
            {
                error = $"{Generator.NameKey} rewrites or deletes content with these parameters; " +
                        "pass confirmDangerous: true to run it.";
                return false;
            }

            var operation = ctx.Pool.Get<OpRunGenerator>();
            operation.Init(Generator, Parameters, start, end, parent, layer, Seed, selection, group, split);
            children.Add(operation);
            return true;
        }

        public override void Applied(AgentStepContext ctx, IReadOnlyList<LevelEditorOperation> children)
        {
            if (children.Count == 0 || children[0] is not OpRunGenerator run) return;

            var ids = run.CreatedIds;
            CreatedIds = new int[ids.Count];
            for (var i = 0; i < ids.Count; i++) CreatedIds[i] = ids[i].value;
        }

        // Start and end are frames of the active timeline; the end is the first frame NOT covered.
        private FrameSpan ClampWindow(AgentStepContext ctx, Level level, out int start, out int end)
        {
            var duration = ctx.Scope is Prefab prefab
                ? prefab.Root.Span.FrameDuration
                : level.Settings.FrameDuration;
            var boundary = FrameRules.EndBoundaryOf(duration);

            start = Math.Min(Math.Max(Start, FrameRules.MinFrame), boundary - 1);
            end = Math.Min(Math.Max(End, start + 1), boundary);
            if (start != Start) ctx.Warn($"start: {Start} -> {start} (the timeline is 1 to {boundary - 1}).");
            if (end != End) ctx.Warn($"end: {End} -> {end} (the end is at most {boundary}, one past the last frame).");
            return FrameSpan.FromBounds(start, end);
        }
    }
}
