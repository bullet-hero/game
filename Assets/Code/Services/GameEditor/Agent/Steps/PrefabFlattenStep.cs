using System.Collections.Generic;
using BH.Core;
using BH.GameEditor.Agent;
using BH.GameEditor.Base;
using BH.GameEditor.Operations.Objects;
using BH.SDK.Models;
using BH.SDK.Models.Primitives;
using BH.Services.GameEditor.Services;

namespace BH.Services.GameEditor.Agent.Steps
{
    /// <summary> <c>prefab_flatten</c>: turns placements into ordinary objects, severing the link to the
    /// template. The level looks the same afterwards. </summary>
    public sealed class PrefabFlattenStep : AgentStep
    {
        public List<AgentObjectRef> Ids = new();
        public bool Recursive;

        public override string Verb => "prefab_flatten";

        public override bool TryPrepare(AgentStepContext ctx, Level level, LevelMeta meta, ref LevelState state,
            List<LevelEditorOperation> children, out string error)
        {
            if (RefuseInTemplate(ctx, Verb, out error)) return false;

            var seen = new HashSet<ObjectId>();
            foreach (var reference in Ids)
            {
                if (!ctx.TryResolveObject(reference, out var id, out _, out error)) return false;
                if (!PrefabFlattenService.CanFlatten(ctx.Scope, id))
                {
                    error = $"{reference} cannot be flattened: it is not a prefab placement, or it is a copy " +
                            "another placement owns.";
                    return false;
                }

                if (!seen.Add(id)) continue;

                var flatten = ctx.Pool.Get<OpLevelObjectPrefabFlatten>();
                flatten.Init(id, Recursive);
                children.Add(flatten);
                ctx.Touch(id);
            }

            return true;
        }
    }
}
