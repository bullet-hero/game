using System.Collections.Generic;
using BH.Core;
using BH.Core.Models.KeyStates;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Interfaces.Keyframes;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.Shared.Collections;

namespace BH.GameEditor.Operations.KeyframeValues
{
    // Carries a whole replacement keyframe, which is what lets it serve as the auto-size TOGGLE as
    // well as the value editor: switching a key between the two kinds is replacing one instance with
    // another at the same frame, so it needs no operation of its own.
    public class OpKeyTextFontSizeValue : KeyframeValueOperation<TextObject, IFontSizeKey, FontSizeKeyState>
    {
        protected override int ModificationField => ModificationFields.FontSizes;
        protected override List<IFontSizeKey> GetKeyframes(TextObject obj) => obj.FontSizes;
        protected override NativeListedHashMap<ObjectId, FontSizeKeyState> GetGroup(ref LevelState levelState)
            => levelState.TextInstances.FontSizeStates;
        protected override FontSizeKeyState ToState(IFontSizeKey keyframe, int framerate) => new(keyframe, framerate);
    }
}
