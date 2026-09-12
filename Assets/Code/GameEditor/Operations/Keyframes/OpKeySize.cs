using System.Collections.Generic;
using BH.Core;
using BH.Core.Models.KeyStates;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Keyframes;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Values;
using BH.SDK.Rules;
using BH.Shared.Collections;

namespace BH.GameEditor.Operations.Keyframes
{
    public class OpKeySize : KeyframeOperation<RectObject, ScaKey, Float2KeyState>
    {
        protected override int ModificationField => ModificationFields.Sizes;
        protected override List<ScaKey> GetKeyframes(RectObject obj) => obj.Sizes;
        protected override NativeListedHashMap<ObjectId, Float2KeyState> GetGroup(ref LevelState levelState)
            => levelState.Instances.Sizes;
        protected override Float2KeyState ToState(ScaKey keyframe, int framerate) => new(keyframe, framerate);

        // THE ONE MEMBER OF THIS FAMILY THAT DOES NOT SEED FROM `defaults`. Every other track's
        // fallback is a value an author would recognise - a position of zero, a scale of one - while
        // Size's is zero because an object with no size keyframes is a group node with no extent
        // (see BH.Shared.defaults.size). Seeding from it would answer "add a size keyframe" with an
        // object sized to nothing, so this reads the CREATION seed instead - the same size this type
        // would have been created with, which for a text is its block rather than a square. Doing it
        // on a bare rect or a prefab placement is the author asking for a rect, and it brings the
        // viewport click back with it (see PickObjectsJob).

        protected override ScaKey BuildNewKeyframe(RectObject obj, int frame)
        {
            var nearest = FindNearest(obj.Sizes, frame);
            var seed = SizeSeed.For(obj, Settings);
            var size = nearest != null
                ? nearest.Scale.Copy()
                : new Vector2Value(seed.x, seed.y);
            return new ScaKey(size, frame, FrameRules.DefaultEase);
        }
    }
}
