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
    public class OpKeyAnchorMaxValue : KeyframeValueOperation<RectObject, AlignmentKey, Float2KeyState>
    {
        protected override int ModificationField => ModificationFields.AnchorsMax;
        protected override List<AlignmentKey> GetKeyframes(RectObject obj) => obj.AnchorsMax;
        protected override NativeListedHashMap<ObjectId, Float2KeyState> GetGroup(ref LevelState levelState)
            => levelState.Instances.AnchorsMax;
        protected override Float2KeyState ToState(AlignmentKey keyframe, int framerate) => new(keyframe, framerate);
    }
}
