using System.Collections.Generic;
using BH.Core;
using BH.Core.Utils;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;

namespace BH.GameEditor.Base
{
    // Moving or resizing an object changes which frames its descendants are VISIBLE on, without
    // changing anything any of them stores: a child's RectObject.Span is the authored span, and only
    // an explicit edit of that child writes to it (see Core's FrameSpanFitMath header). So an edit
    // that moves a span has nothing to cascade into the model - it only has to bring the runtime
    // mirror back in line, which is what this does.
    //
    // That is why there is no Revert here and nothing is remembered between calls. LevelState is a
    // pure function of the model, so Undo restores the model and calls Resync again, exactly like
    // Redo does - the old SpanCascadeCache had to remember every span it had overwritten precisely
    // because it overwrote them, and it is the overwriting that is gone.
    //
    // The walk is top-down (FrameSpanFitMath.GetSubtreeTopDown) for the same reason the resolver
    // recurses upwards: a child is clipped by an ancestor that may itself be clipped.

    /// <summary> Brings LevelState back in line with an object's subtree after its span changed. </summary>
    public static class SpanStateResync
    {
        /// <summary> Re-resolves an object and every descendant into the interval tree. </summary>
        public static void Resync(IObjectScope scope, ObjectId rootId, ref LevelState levelState)
        {
            if (scope?.Objects == null) return;
            if (!levelState.Initialized) return; // no level open: nothing to mirror into yet

            var cache = new Dictionary<ObjectId, FrameSpan>();
            SyncOne(scope, rootId, cache, ref levelState);

            foreach (var id in FrameSpanFitMath.GetSubtreeTopDown(scope, rootId))
                SyncOne(scope, id, cache, ref levelState);
        }

        // An object clipped away entirely leaves the tree rather than shrinking to one frame there:
        // see FrameSpanFitMath.TryResolve for why a one-frame span is the wrong answer.
        private static void SyncOne(IObjectScope scope, ObjectId objectId,
            Dictionary<ObjectId, FrameSpan> cache, ref LevelState levelState)
        {
            if (!scope.Objects.ContainsKey(objectId)) return;

            if (FrameSpanFitMath.TryResolve(scope, objectId, cache, out var played))
                levelState.Ids.UpdateSpan(objectId, played);
            else
                levelState.Ids.ClearSpan(objectId);
        }

        // Only the edited object needs this, never its descendants: their authored spans did not
        // change, and this cache is authored on purpose - it is the base every keyframe of the object
        // is stored local to, so clipping it would slide the animation rather than hide its tail.
        //
        // THE OBJECT AND NOT ITS ID, because one object type answers this question with a different
        // number: a placement's keyframes are read from where it plays its TEMPLATE from, which its
        // in-point pulls back (PlacementTrimMath.InstanceSpan, the same call RectInstance's own
        // constructor makes). Writing the raw span here re-derived that origin as a plain S and
        // slid a trimmed placement's own seven tracks against the children it places - silently,
        // since a placement with no in-point is the common case and reads identically either way.

        /// <summary> The authored half of a span change: the RectInstance frame range the simulation
        /// resolves this object's keyframes against. </summary>
        public static void SyncAuthored(ref LevelState levelState, RectObject obj,
            in FrameSpan authoredSpan, int framerate)
        {
            if (obj == null) return;
            if (!levelState.Initialized) return;

            levelState.Instances.SetFrameRange(obj.ObjectId,
                PlacementTrimMath.InstanceSpan(obj, authoredSpan), framerate);
        }
    }
}