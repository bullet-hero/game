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
    // ONE COLOUR, THREE SURFACES, AND THEY HAD THREE COPIES OF THE RULE. The Level timeline, the
    // Prefab timeline and the Local timeline all draw "this came from a template and still says what
    // the template says" in the same tint, and each one decided for itself what that means - which is
    // three chances for one of them to keep tinting content the author has since taken ownership of.
    // The views own the drawing; this owns the question.
    //
    // THE TINT MEANS INHERITED, NOT OVERRIDDEN, and that direction is easy to get backwards: a clip
    // or a track is tinted while it is still the template's, and the tint DROPS the moment an
    // override lands on it, because from then on the object is instance-specific.
    public static class PrefabTintRules
    {
        /// <summary> Every id in this scope that came from a prefab template: each placement, plus
        /// everything each one materialized. </summary>
        public static void CollectPrefabSourced(IObjectScope scope, HashSet<ObjectId> into)
        {
            into.Clear();
            if (scope?.Objects == null) return;

            // Its own pass over the scope rather than a test inside the caller's row loop: a
            // placement can be discovered before or after the children it tags, in dictionary
            // iteration order. Nested placements need nothing extra - a placement inside a TEMPLATE
            // is an ordinary entry in that template's own Objects, so the same sweep finds it.
            foreach (var obj in scope.Objects.Values)
            {
                if (obj is not PrefabObject placement) continue;

                into.Add(placement.ObjectId);
                foreach (var outerId in placement.ObjectIds.Values)
                    into.Add(outerId);
            }
        }

        // A PLACEMENT'S OWN TRACKS ARE OVERRIDABLE NOW, which is what this used to get wrong: while
        // a template had no root, nothing was ever written onto a placement from the template and
        // "the bound object is a placement" could stand in for "every track of it is the prefab's".
        // Since Prefab.Root exists, PrefabRootUtils.ApplyRoot writes the template's seven tracks onto
        // the placement on every materialize and every resync, and dragging or keyframing the
        // placement records an override to survive that (see ModificationRecorder's case 2) - so a
        // placement whose Position the author has taken over went on reading as inherited, in the one
        // colour that says the author has not touched it.
        //
        // Asking ModificationRecorder is what makes the two cases one question: it answers both "who
        // owns an override for this track" (the outer placement for a materialized child, the
        // placement itself for its own template-owned half) and "is one stored". An owner with
        // nothing stored is exactly inheritance; no owner at all is the scope's own native content.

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
