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
    public class OpKeyTextColorValue : KeyframeValueOperation<TextObject, Color4Key, Color4KeyState>
    {
        protected override int ModificationField => ModificationFields.TextColors;
        protected override List<Color4Key> GetKeyframes(TextObject obj) => obj.Colors;
        protected override NativeListedHashMap<ObjectId, Color4KeyState> GetGroup(ref LevelState levelState)
            => levelState.TextInstances.ClrStates;
        protected override Color4KeyState ToState(Color4Key keyframe, int framerate) => new(keyframe, framerate);
    }
}
