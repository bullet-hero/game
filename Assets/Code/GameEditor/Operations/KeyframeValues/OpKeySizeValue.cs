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
    public class OpKeySizeValue : KeyframeValueOperation<RectObject, ScaKey, Float2KeyState>
    {
        protected override int ModificationField => ModificationFields.Sizes;
        protected override List<ScaKey> GetKeyframes(RectObject obj) => obj.Sizes;
        protected override NativeListedHashMap<ObjectId, Float2KeyState> GetGroup(ref LevelState levelState)
            => levelState.Instances.Sizes;
        protected override Float2KeyState ToState(ScaKey keyframe, int framerate) => new(keyframe, framerate);
    }
}
