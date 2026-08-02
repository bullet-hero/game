using System.Collections.Generic;
using BH.Core;
using BH.Core.Models.KeyStates;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Keyframes;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Values;
using BH.SDK.Rules;
using BH.Shared.Collections;

namespace BH.GameEditor.Operations.Keyframes
{
    public class OpKeyTextFontSize : KeyframeOperation<TextObject, FloatKey, FloatKeyState>
    {
        protected override string ModificationPath => Names.FontSize;
        protected override List<FloatKey> GetKeyframes(TextObject obj) => obj.FontSizes;
        protected override NativeListedHashMap<ObjectId, FloatKeyState> GetGroup(ref LevelState levelState)
            => levelState.TextInstances.FontSizeStates;
        protected override FloatKeyState ToState(FloatKey keyframe, int framerate) => new(keyframe, framerate);

        protected override FloatKey BuildNewKeyframe(TextObject obj, int frame)
        {
            var nearest = FindNearest(obj.FontSizes, frame);
            var value = nearest != null ? nearest.Value.Copy() : new FloatValue(TextRules.FontSize_Fallback);
            return new FloatKey(value, frame, FrameRules.DefaultEase);
        }
    }
}
