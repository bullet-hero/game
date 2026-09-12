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
    public class OpKeyPosition : KeyframeOperation<RectObject, PosKey, Float2KeyState>
    {
        protected override int ModificationField => ModificationFields.Positions;
        protected override List<PosKey> GetKeyframes(RectObject obj) => obj.Positions;
        protected override NativeListedHashMap<ObjectId, Float2KeyState> GetGroup(ref LevelState levelState)
            => levelState.Instances.Positions;
        protected override Float2KeyState ToState(PosKey keyframe, int framerate) => new(keyframe, framerate);

        protected override PosKey BuildNewKeyframe(RectObject obj, int frame)
        {
            var nearest = FindNearest(obj.Positions, frame);
            var pos = nearest != null ? nearest.Pos.Copy() : new Vector2Value(defaults.position.x, defaults.position.y);
            return new PosKey(pos, frame, FrameRules.DefaultEase);
        }
    }
}
