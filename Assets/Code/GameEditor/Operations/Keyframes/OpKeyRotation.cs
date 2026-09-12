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
    public class OpKeyRotation : KeyframeOperation<RectObject, AngleKey, FloatKeyState>
    {
        protected override int ModificationField => ModificationFields.Rotations;
        protected override List<AngleKey> GetKeyframes(RectObject obj) => obj.Rotations;
        protected override NativeListedHashMap<ObjectId, FloatKeyState> GetGroup(ref LevelState levelState)
            => levelState.Instances.Rotations;
        protected override FloatKeyState ToState(AngleKey keyframe, int framerate) => new(keyframe, framerate);

        protected override AngleKey BuildNewKeyframe(RectObject obj, int frame)
        {
            var nearest = FindNearest(obj.Rotations, frame);
            var angle = nearest != null ? nearest.Angle.Copy() : new FloatValue(defaults.rotation);
            return new AngleKey(angle, frame, FrameRules.DefaultEase);
        }
    }
}
