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
    public class OpKeyTextAppearing : KeyframeOperation<TextObject, AppearingKey, TextEffectKeyState>
    {
        protected override int ModificationField => ModificationFields.Appearings;
        protected override List<AppearingKey> GetKeyframes(TextObject obj) => obj.Appearings;
        protected override NativeListedHashMap<ObjectId, TextEffectKeyState> GetGroup(ref LevelState levelState)
            => levelState.TextInstances.AppearingStates;
        protected override TextEffectKeyState ToState(AppearingKey keyframe, int framerate) => new(keyframe, framerate);

        // A new key inherits the nearest one's mode as well as its value, so extending a track
        // continues what it was doing instead of snapping back to the default mid-animation.
        protected override AppearingKey BuildNewKeyframe(TextObject obj, int frame)
        {
            var nearest = FindNearest(obj.Appearings, frame);
            var value = nearest?.Value ?? TextRules.Appearing_Fallback;
            var mode = nearest?.Mode ?? TextRules.AppearingMode_Default;
            return new AppearingKey(value, frame, mode, FrameRules.DefaultEase);
        }
    }
}
