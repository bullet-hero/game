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
    public class OpKeyTextFontSizeValue : KeyframeValueOperation<TextObject, FloatKey, FloatKeyState>
    {
        protected override string ModificationPath => Names.FontSize;
        protected override List<FloatKey> GetKeyframes(TextObject obj) => obj.FontSizes;
        protected override NativeListedHashMap<ObjectId, FloatKeyState> GetGroup(ref LevelState levelState)
            => levelState.TextInstances.FontSizeStates;
        protected override FloatKeyState ToState(FloatKey keyframe, int framerate) => new(keyframe, framerate);
    }
}
