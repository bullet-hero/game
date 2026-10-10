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

        // The one member NOT seeded from `defaults`: defaults.size is zero (a group node has no extent), so
        // this asks the CREATION seed (SizeSeed) instead. Adding it to a bare rect or placement brings back
        // its viewport click (PickObjectsJob).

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
