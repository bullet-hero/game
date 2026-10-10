using System.Collections.Generic;
using BH.Core;
using BH.GameEditor.Agent;
using BH.GameEditor.Base;
using BH.GameEditor.Operations.Objects;
using BH.SDK.Models;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;
using BH.Services.GameEditor.Services;

namespace BH.Services.GameEditor.Agent.Steps
{
    /// <summary> <c>prefab_pack</c>: moves objects into a new template and leaves one placement where they were,
    /// named by a <c>$ref</c>. What may be packed is <see cref="PrefabPackService"/>'s answer. </summary>
    public sealed class PrefabPackStep : AgentStep
    {
        public string Ref;
        public List<AgentObjectRef> Ids = new();
        public string Name;

        public override string Verb => "prefab_pack";

        public override bool TryPrepare(AgentStepContext ctx, Level level, LevelMeta meta, ref LevelState state,
            List<LevelEditorOperation> children, out string error)
        {
            if (RefuseInTemplate(ctx, Verb, out error)) return false;
            if (ctx.IsRefDefined(Ref))
            {
                error = $"{Ref} is already used by an earlier create.";
                return false;
            }

            if (level.Resources.Prefabs.Count >= LevelRules.MaxPrefabs)
            {
                error = $"the level already holds {LevelRules.MaxPrefabs} prefabs.";
                return false;
            }

            var roots = new List<ObjectId>(Ids.Count);
            foreach (var reference in Ids)
            {
                if (!ctx.TryResolveObject(reference, out var id, out _, out error)) return false;
                if (!PrefabPackService.CanPack(ctx.Scope, id))
                {
                    error = $"{reference} cannot be packed: it is a prefab placement, or a copy another " +
                            "placement owns.";
                    return false;
                }

                if (!roots.Contains(id)) roots.Add(id);
            }

            if (PrefabPackService.WouldExceedDepth(ctx.Scope, roots))
            {
                error = $"packing these would nest deeper than {LevelRules.MaxObjectDepth} levels.";
                return false;
            }

            var name = Name != null
                ? ClampText(ctx, "name", Name, ValueRules.MaxEditorName)
                : PrefabPackService.ResolveName(ctx.Scope, roots);
            var pack = ctx.Pool.Get<OpLevelObjectPrefabPack>();
            pack.Init(roots, name);
            children.Add(pack);
            return true;
        }

        public override void Applied(AgentStepContext ctx, IReadOnlyList<LevelEditorOperation> children)
        {
            var pack = (OpLevelObjectPrefabPack)children[0];
            ctx.TryDefineRef(Ref, pack.CreatedObjectId);
            ctx.DefinePrefab(Ref, pack.CreatedPrefabId);
            ctx.Touch(pack.CreatedObjectId);
            ctx.AppliedCreates++;
        }
    }
}
