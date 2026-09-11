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
    public class OpKeyTextAppearingValue : KeyframeValueOperation<TextObject, AppearingKey, TextEffectKeyState>
    {
        protected override int ModificationField => ModificationFields.Appearings;
        protected override List<AppearingKey> GetKeyframes(TextObject obj) => obj.Appearings;
        protected override NativeListedHashMap<ObjectId, TextEffectKeyState> GetGroup(ref LevelState levelState)
            => levelState.TextInstances.AppearingStates;
        protected override TextEffectKeyState ToState(AppearingKey keyframe, int framerate) => new(keyframe, framerate);
    }
}
