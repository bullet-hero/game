using System.Collections.Generic;
using BH.Core;
using BH.Core.Models.KeyStates;
using BH.GameEditor.Base;
using BH.SDK;
using BH.SDK.Models;
using BH.SDK.Models.Keyframes;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Values;
using BH.SDK.Rules;
using BH.Shared;
using BH.Shared.Collections;

namespace BH.GameEditor.Operations.Keyframes
{
    public class OpKeyScale : KeyframeOperation<RectObject, ScaKey, Float2KeyState>
    {
        protected override int ModificationField => ModificationFields.Scales;
        protected override List<ScaKey> GetKeyframes(RectObject obj) => obj.Scales;
        protected override NativeListedHashMap<ObjectId, Float2KeyState> GetGroup(ref LevelState levelState)
            => levelState.Instances.Scales;
        protected override Float2KeyState ToState(ScaKey keyframe, int framerate) => new(keyframe, framerate);

        protected override ScaKey BuildNewKeyframe(RectObject obj, int frame)
        {
            var nearest = FindNearest(obj.Scales, frame);
            var scale = nearest != null ? nearest.Scale.Copy() : new Vector2Value(defaults.scale.x, defaults.scale.y);
            return new ScaKey(scale, frame, FrameRules.DefaultEase);
        }
    }
}
