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

        // A preset carries its curves itself, as Unity's own types (editable in the ordinary inspector),
        // converted once at registration.

        /// <summary> Scale-over-life X, when State.scale.type is a curve type. </summary>
        [SerializeField] private AnimationCurve _scaleCurveX = new();
        /// <summary> Scale-over-life Y, when State.scale.type is a curve type. </summary>
        [SerializeField] private AnimationCurve _scaleCurveY = new();
        /// <summary> Angle-over-life, when State.angle.type is a curve type. </summary>
        [SerializeField] private AnimationCurve _angleCurve = new();
        /// <summary> Colour ramp, when State.color.type is a gradient type. </summary>
        [SerializeField] private Gradient _colorGradient = new();

        // Beside the state because a ShapeId is a Guid (SerializableGuid is managed, not for a job's struct);
        // filled at registration (EffectInstancesGroup.AddState). Defaults to the quad, not Empty: Empty
        // draws nothing.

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