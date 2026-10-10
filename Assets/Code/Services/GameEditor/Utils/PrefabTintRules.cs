using System.Collections.Generic;
using BH.Core.Utils;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.Services.GameEditor.Models;

namespace BH.Services.GameEditor.Utils
{
    // One colour, three surfaces (Level, Prefab and Local timelines), one rule: the views draw, this decides.
    // The tint means INHERITED, not overridden: a clip or track is tinted while it is still the template's
    // and the tint DROPS once an override lands, since the object is then instance-specific.
    public static class PrefabTintRules
    {
        /// <summary> Every id in this scope that came from a prefab template: each placement, plus
        /// everything each one materialized. </summary>
        public static void CollectPrefabSourced(IObjectScope scope, HashSet<ObjectId> into)
        {
            into.Clear();
            if (scope?.Objects == null) return;

            // Its own pass over the scope: a placement can be found before or after its children in
            // dictionary order. A nested placement is an ordinary entry of the template's Objects, so the
            // same sweep finds it.
            foreach (var obj in scope.Objects.Values)
            {
                if (obj is not PrefabObject placement) continue;

                into.Add(placement.ObjectId);
                foreach (var outerId in placement.ObjectIds.Values)
                    into.Add(outerId);
            }
        }

        // A placement's own tracks are overridable: ApplyRoot writes the template's seven tracks onto it on
        // every materialize and resync, and an edit records an override (ModificationRecorder case 2). Asking
        // the recorder makes both one question: an owner with nothing stored is inheritance.

        /// <summary> Whether this track still reads exactly what the template says - the placement's
        /// own half included - and therefore draws in the prefab tint. <paramref name="owners"/> is
        /// the caller's copy -> placement index for <paramref name="scope"/>, or null to scan. </summary>
        public static bool IsTrackInherited(IObjectScope scope, ObjectId objectId, RectObject obj,
            KeyTrack track, PlacementOwnerIndex owners = null)
        {
            if (obj == null) return false;

            var field = KeyTrackModificationFields.Get(track, obj);
            if (field == ModificationFields.None) return false;

            var overridden = ModificationRecorder.TryFind(scope, objectId, field, owners, out var owner, out _, out _);
            return owner != null && !overridden;
        }
    }
}
