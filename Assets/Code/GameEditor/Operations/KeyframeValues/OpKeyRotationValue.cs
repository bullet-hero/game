using System.Collections.Generic;
using BH.Core;
using BH.Core.Models.KeyStates;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Keyframes;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.Shared.Collections;

namespace BH.GameEditor.Operations.KeyframeValues
{
    public class OpKeyRotationValue : KeyframeValueOperation<RectObject, AngleKey, FloatKeyState>
    {
        protected override int ModificationField => ModificationFields.Rotations;
        protected override List<AngleKey> GetKeyframes(RectObject obj) => obj.Rotations;
        protected override NativeListedHashMap<ObjectId, FloatKeyState> GetGroup(ref LevelState levelState)
            => levelState.Instances.Rotations;
        protected override FloatKeyState ToState(AngleKey keyframe, int framerate) => new(keyframe, framerate);
    }
}
