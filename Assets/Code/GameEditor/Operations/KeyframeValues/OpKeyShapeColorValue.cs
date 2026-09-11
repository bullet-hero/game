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
    public class OpKeyShapeColorValue : KeyframeValueOperation<ShapeObject, IColor4X4Key, Color4X4KeyState>
    {
        protected override int ModificationField => ModificationFields.ShapeColors;

        // Editing any corner's alpha is the textbook Auto flip - see ShapeVerdictResync.
        protected override bool ResyncsShaderVerdict => true;

        protected override List<IColor4X4Key> GetKeyframes(ShapeObject obj) => obj.Colors;
        protected override NativeListedHashMap<ObjectId, Color4X4KeyState> GetGroup(ref LevelState levelState)
            => levelState.ShapeInstances.ColorStates;
        protected override Color4X4KeyState ToState(IColor4X4Key keyframe, int framerate) => new(keyframe, framerate);
    }
}
