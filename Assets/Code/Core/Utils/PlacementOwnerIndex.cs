using System.Collections.Generic;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;

namespace BH.Core.Utils
{
    // The indexed form of PrefabMaterializer.TryFindOwningPlacement, for READ-ONLY passes only: a Redo
    // mutates Objects/ObjectIds while it runs, so an index built before it would answer from stale state.
    // The owner of an instance decides when it is stale (LevelEditor.GetPlacementOwners).

    /// <summary> Copy id -> the placement that materialized it, for one scope, built in one pass. </summary>
    public sealed class PlacementOwnerIndex
    {
        private readonly Dictionary<ObjectId, PrefabObject> _ownerByCopyId = new();

        /// <summary> The scope the index was last built from; null before the first build. </summary>
        public IObjectScope Scope { get; private set; }

        /// <summary> Rebuilds from <paramref name="scope"/>. The first placement listing a copy wins,
        /// which is exactly the order the linear scan answers in. </summary>
        public void Build(IObjectScope scope)
        {
            _ownerByCopyId.Clear();
            Scope = scope;

            if (scope?.Objects == null) return;

            foreach (var obj in scope.Objects.Values)
            {
                if (obj is not PrefabObject placement || placement.ObjectIds == null) continue;
                foreach (var outerId in placement.ObjectIds.Values)
                    _ownerByCopyId.TryAdd(outerId, placement);
            }
        }

        /// <summary> The placement whose materialized copies include <paramref name="copyId"/>. </summary>
        public bool TryGetOwner(ObjectId copyId, out PrefabObject placement) =>
            _ownerByCopyId.TryGetValue(copyId, out placement);
    }
}
