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
    public class OpKeyShapeUVValue : KeyframeValueOperation<ShapeObject, UVKey, Float4KeyState>
    {
        protected override int ModificationField => ModificationFields.UVs;

        // Kept in step with OpKeyShapeUV: the track's mere existence decides the verdict, so an
        // in-place edit cannot flip it today - but a resolver that ever reads the VALUES would make
        // this the one call site nobody thinks to add, and it costs a hash lookup.
        protected override bool ResyncsShaderVerdict => true;

        protected override List<UVKey> GetKeyframes(ShapeObject obj) => obj.UVs;
        protected override NativeListedHashMap<ObjectId, Float4KeyState> GetGroup(ref LevelState levelState)
            => levelState.ShapeInstances.UVStates;
        protected override Float4KeyState ToState(UVKey keyframe, int framerate) => new(keyframe, framerate);
    }
}
