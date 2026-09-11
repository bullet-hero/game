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
    public class OpKeyTextFillmentValue : KeyframeValueOperation<TextObject, FillmentKey, TextEffectKeyState>
    {
        protected override int ModificationField => ModificationFields.Fillments;
        protected override List<FillmentKey> GetKeyframes(TextObject obj) => obj.Fillments;
        protected override NativeListedHashMap<ObjectId, TextEffectKeyState> GetGroup(ref LevelState levelState)
            => levelState.TextInstances.FillmentStates;
        protected override TextEffectKeyState ToState(FillmentKey keyframe, int framerate) => new(keyframe, framerate);
    }
}
