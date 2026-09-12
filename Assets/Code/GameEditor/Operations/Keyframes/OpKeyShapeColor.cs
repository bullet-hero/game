using System.Collections.Generic;
using BH.Core;
using BH.Core.Models.KeyStates;
using BH.GameEditor.Base;
using BH.SDK;
using BH.SDK.Models;
using BH.SDK.Models.Interfaces.Keyframes;
using BH.SDK.Models.Keyframes;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Values;
using BH.SDK.Rules;
using BH.Shared;
using BH.Shared.Collections;

namespace BH.GameEditor.Operations.Keyframes
{
    public class OpKeyShapeColor : KeyframeOperation<ShapeObject, IColor4X4Key, Color4X4KeyState>
    {
        protected override int ModificationField => ModificationFields.ShapeColors;

        // An emptied colour track falls back to defaults (alpha 1) and a repopulated one need not,
        // so Add and Remove both move the Auto verdict on their own.
        protected override bool ResyncsShaderVerdict => true;

        protected override List<IColor4X4Key> GetKeyframes(ShapeObject obj) => obj.Colors;
        protected override NativeListedHashMap<ObjectId, Color4X4KeyState> GetGroup(ref LevelState levelState)
            => levelState.ShapeInstances.ColorStates;
        protected override Color4X4KeyState ToState(IColor4X4Key keyframe, int framerate) => new(keyframe, framerate);

        protected override IColor4X4Key BuildNewKeyframe(ShapeObject obj, int frame)
        {
            var nearest = FindNearest(obj.Colors, frame);
            // Copy() preserves whichever concrete variant the neighbor is (uniform/horizontal/
            // vertical/bari-centric), just with the OLD frame - overwrite Frame/Ease afterwards.
            var result = nearest != null
                ? nearest.Copy()
                : new Color4Key(new Color4Value(defaults.color.x, defaults.color.y, defaults.color.z, defaults.color.w), frame, FrameRules.DefaultEase);
            result.Frame = frame;
            result.Ease = FrameRules.DefaultEase;
            return result;
        }
    }
}
