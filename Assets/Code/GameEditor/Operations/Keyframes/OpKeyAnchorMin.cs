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
    public class OpKeyAnchorMin : KeyframeOperation<RectObject, AlignmentKey, Float2KeyState>
    {
        protected override int ModificationField => ModificationFields.AnchorsMin;
        protected override List<AlignmentKey> GetKeyframes(RectObject obj) => obj.AnchorsMin;
        protected override NativeListedHashMap<ObjectId, Float2KeyState> GetGroup(ref LevelState levelState)
            => levelState.Instances.AnchorsMin;
        protected override Float2KeyState ToState(AlignmentKey keyframe, int framerate) => new(keyframe, framerate);

        protected override AlignmentKey BuildNewKeyframe(RectObject obj, int frame)
        {
            var nearest = FindNearest(obj.AnchorsMin, frame);
            var value = nearest != null ? nearest.Value.Copy() : new Vector2Value(defaults.anchor_min.x, defaults.anchor_min.y);
            return new AlignmentKey(value, frame, FrameRules.DefaultEase);
        }
    }
}
