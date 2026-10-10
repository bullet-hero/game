using System.Collections.Generic;
using BH.Core;
using BH.Core.Models.KeyStates;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Interfaces.Keyframes;
using BH.SDK.Models.Keyframes;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Values;
using BH.SDK.Rules;
using BH.Shared.Collections;

namespace BH.GameEditor.Operations.Keyframes
{
    public class OpKeyTextFontSize : KeyframeOperation<TextObject, IFontSizeKey, FontSizeKeyState>
    {
        protected override int ModificationField => ModificationFields.FontSizes;
        protected override List<IFontSizeKey> GetKeyframes(TextObject obj) => obj.FontSizes;
        protected override NativeListedHashMap<ObjectId, FontSizeKeyState> GetGroup(ref LevelState levelState)
            => levelState.TextInstances.FontSizeStates;
        protected override FontSizeKeyState ToState(IFontSizeKey keyframe, int framerate) => new(keyframe, framerate);

        // The nearest key is copied WHOLE, kind included, so a key added inside an auto-sized stretch stays
        // auto; only an empty track chooses a kind, and it chooses plain.
        protected override IFontSizeKey BuildNewKeyframe(TextObject obj, int frame)
        {
            var nearest = FindNearest(obj.FontSizes, frame);
            if (nearest == null)
                return new FontSizeKey(new FloatValue(TextRules.FontSize_Fallback), frame, FrameRules.DefaultEase);

            var keyframe = nearest.Copy();
            keyframe.Frame = frame;
            keyframe.Ease = FrameRules.DefaultEase;
            return keyframe;
        }
    }
}
