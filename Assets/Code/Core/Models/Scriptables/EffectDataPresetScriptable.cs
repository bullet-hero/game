using BH.Core.Models.States;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;
using BH.Shared.Primitives;
using UnityEngine;

namespace BH.Core.Models.Scriptables
{
    [CreateAssetMenu(menuName = "Game/Presets/" + nameof(EffectDataPresetScriptable),
        fileName = nameof(EffectDataPresetScriptable))]
    public class EffectDataPresetScriptable : ScriptableObject
    {
        [SerializeField] private SerializableGuid _guid = new();
        [SerializeField] private EffectState _state = EffectState.Default;

        // Curves and the gradient left EffectState when CurveState/GradientState were removed, so a
        // preset has to carry them itself - and as Unity's own types rather than the SDK's, since
        // that is what makes them editable with the ordinary curve/gradient inspector instead of a
        // hand-written drawer over a list of keys. They are converted once, at registration.

        /// <summary> Scale-over-life X, when State.scale.type is a curve type. </summary>
        [SerializeField] private AnimationCurve _scaleCurveX = new();
        /// <summary> Scale-over-life Y, when State.scale.type is a curve type. </summary>
        [SerializeField] private AnimationCurve _scaleCurveY = new();
        /// <summary> Angle-over-life, when State.angle.type is a curve type. </summary>
        [SerializeField] private AnimationCurve _angleCurve = new();
        /// <summary> Colour ramp, when State.color.type is a gradient type. </summary>
        [SerializeField] private Gradient _colorGradient = new();

        // Beside the state for the same reason the curves are, and a different cause: a ShapeId is a
        // Guid, which Unity serializes only through SerializableGuid - a managed class, so it cannot
        // live inside a state struct that jobs read. The runtime field is filled at registration
        // (EffectInstancesGroup.AddState), exactly like curvesHash.
        //
        // It defaults to the SAME value an authored effect does (the quad), not to Empty: Empty is
        // ShapeId.Null, which means "draw no particles at all", so a preset created with it would
        // come out invisible with nothing to point at.

        /// <summary> Geometry each particle draws with. Null draws nothing. </summary>
        [SerializeField] private SerializableGuid _particleShapeGuid =
            new(EffectRules.Core.ParticleShapeId_Default.value);

        public EffectState State => _state;
        public ShapeId ParticleShapeId => new(_particleShapeGuid);
        public AnimationCurve ScaleCurveX => _scaleCurveX;
        public AnimationCurve ScaleCurveY => _scaleCurveY;
        public AnimationCurve AngleCurve => _angleCurve;
        public Gradient ColorGradient => _colorGradient;

        public EffectId EffectId => new(_guid);
    }
}