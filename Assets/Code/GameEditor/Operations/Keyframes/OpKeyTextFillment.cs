using System.Collections.Generic;
using BH.Core;
using BH.Core.Models.KeyStates;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Keyframes;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;
using BH.Shared.Collections;

namespace BH.GameEditor.Operations.Keyframes
{
    public class OpKeyTextFillment : KeyframeOperation<TextObject, FillmentKey, TextEffectKeyState>
    {
        protected override int ModificationField => ModificationFields.Fillments;
        protected override List<FillmentKey> GetKeyframes(TextObject obj) => obj.Fillments;
        protected override NativeListedHashMap<ObjectId, TextEffectKeyState> GetGroup(ref LevelState levelState)
            => levelState.TextInstances.FillmentStates;
        protected override TextEffectKeyState ToState(FillmentKey keyframe, int framerate) => new(keyframe, framerate);

        // A new key inherits the nearest one's direction as well as its value, so extending a track
        // continues what it was doing instead of snapping back to the default mid-animation.
        protected override FillmentKey BuildNewKeyframe(TextObject obj, int frame)
        {
            var nearest = FindNearest(obj.Fillments, frame);
            var value = nearest?.Value ?? TextRules.Fillment_Fallback;
            var direction = nearest?.Direction ?? TextRules.FillDirection_Default;
            return new FillmentKey(value, frame, direction, FrameRules.DefaultEase);
        }
    }
}
