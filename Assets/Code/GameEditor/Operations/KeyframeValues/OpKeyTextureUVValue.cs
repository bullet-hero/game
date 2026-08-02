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
    public class OpKeyTextureUVValue : KeyframeValueOperation<TextureObject, UVKey, Float4KeyState>
    {
        protected override string ModificationPath => Names.UV;
        protected override List<UVKey> GetKeyframes(TextureObject obj) => obj.UVs;
        protected override NativeListedHashMap<ObjectId, Float4KeyState> GetGroup(ref LevelState levelState)
            => levelState.TextureInstances.UVStates;
        protected override Float4KeyState ToState(UVKey keyframe, int framerate) => new(keyframe, framerate);
    }
}
