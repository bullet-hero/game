using System.Collections.Generic;
using BH.Core;
using BH.Core.Models.KeyStates;
using BH.GameEditor.Base;
using BH.SDK;
using BH.SDK.Models;
using BH.SDK.Models.Keyframes;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Values;
using BH.SDK.Rules;
using BH.Shared;
using BH.Shared.Collections;

namespace BH.GameEditor.Operations.Keyframes
{
    public class OpKeyTextColor : KeyframeOperation<TextObject, Color4Key, Color4KeyState>
    {
        protected override int ModificationField => ModificationFields.TextColors;
        protected override List<Color4Key> GetKeyframes(TextObject obj) => obj.Colors;
        protected override NativeListedHashMap<ObjectId, Color4KeyState> GetGroup(ref LevelState levelState)
            => levelState.TextInstances.ClrStates;
        protected override Color4KeyState ToState(Color4Key keyframe, int framerate) => new(keyframe, framerate);

        protected override Color4Key BuildNewKeyframe(TextObject obj, int frame)
        {
            var nearest = FindNearest(obj.Colors, frame);
            var value = nearest != null
                ? nearest.Value.Copy()
                : new Color4Value(defaults.color.x, defaults.color.y, defaults.color.z, defaults.color.w);
            return new Color4Key(value, frame, FrameRules.DefaultEase);
        }
    }
}
