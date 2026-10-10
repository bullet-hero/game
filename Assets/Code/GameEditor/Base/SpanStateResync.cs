using System.Collections.Generic;
using BH.Core;
using BH.Core.Utils;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;

namespace BH.GameEditor.Base
{
    // Moving or resizing a span changes which frames descendants are VISIBLE, not what they store, so this
    // only re-mirrors LevelState; no Revert, Undo resyncs too. Top-down (FrameSpanFitMath.GetSubtreeTopDown):
    // a child is clipped by an ancestor that may itself be clipped.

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

        // Only the edited object (descendants' authored spans did not change); this cache stays AUTHORED.
        // Takes the OBJECT, not its id: a placement reads its keyframes from its template origin
        // (PlacementTrimMath.InstanceSpan), and the raw span would slide a trimmed placement's tracks.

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