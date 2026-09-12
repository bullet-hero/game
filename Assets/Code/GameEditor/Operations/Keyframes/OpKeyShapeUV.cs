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
    public class OpKeyShapeUV : KeyframeOperation<ShapeObject, UVKey, Float4KeyState>
    {
        protected override int ModificationField => ModificationFields.UVs;

        // A UV track flips the verdict by merely EXISTING - any key at all lets the shape sample a
        // neighbouring atlas cell's padding - so the first Add and the last Remove are the change.
        protected override bool ResyncsShaderVerdict => true;

        protected override List<UVKey> GetKeyframes(ShapeObject obj) => obj.UVs;
        protected override NativeListedHashMap<ObjectId, Float4KeyState> GetGroup(ref LevelState levelState)
            => levelState.ShapeInstances.UVStates;
        protected override Float4KeyState ToState(UVKey keyframe, int framerate) => new(keyframe, framerate);

        protected override UVKey BuildNewKeyframe(ShapeObject obj, int frame)
        {
            var nearest = FindNearest(obj.UVs, frame);
            var tilling = nearest != null ? nearest.Tiling.Copy() : new Vector2Value(defaults.uv.x, defaults.uv.y);
            var offset = nearest != null ? nearest.Offset.Copy() : new Vector2Value(defaults.uv.z, defaults.uv.w);
            return new UVKey(tilling, offset, frame, FrameRules.DefaultEase);
        }
    }
}
