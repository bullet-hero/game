using BH.SDK.Rules;
using UnityEngine;

// ReSharper disable InconsistentNaming

namespace BH.Core.Utils
{
    // Burst reads this type, which is why it is not part of EffectGameStatic: touching one static runs
    // the WHOLE type's static constructor at compile time, and one Shader.PropertyToID there fails
    // every job with BC1091. A default value belongs here, an engine handle there.

    /// <summary>
    /// Default values of every effect property, mirrored from <see cref="EffectRules"/> as engine types.
    /// The override mask compares against these: a value equal to one is never pushed to the VFX graph.
    /// </summary>
    public static class EffectDefaults
    {
        public static readonly Vector4 Core_ParticleTextureUV_Default = new(
            EffectRules.Core.TextureResourceUV_X_Default,
            EffectRules.Core.TextureResourceUV_Y_Default,
            EffectRules.Core.TextureResourceUV_Z_Default,
            EffectRules.Core.TextureResourceUV_W_Default);

        public static readonly Vector2 Core_LifetimeBounds_Default = new(
            EffectRules.Core.LifetimeBounds_X_Default,
            EffectRules.Core.LifetimeBounds_Y_Default);
        public static readonly Vector2 Core_Pivot_Default = new(
            EffectRules.Core.Pivot_X_Default,
            EffectRules.Core.Pivot_Y_Default);
        public static readonly Vector2 Core_GravityConstraint_Default = new(
            EffectRules.Core.GravityConstraint_X_Default,
            EffectRules.Core.GravityConstraint_Y_Default);

        public static readonly Vector2 Shape_LineStart_Default = new(
            EffectRules.Shape.LineStart_X_Default,
            EffectRules.Shape.LineStart_Y_Default);
        public static readonly Vector2 Shape_LineEnd_Default = new(
            EffectRules.Shape.LineEnd_X_Default,
            EffectRules.Shape.LineEnd_Y_Default);
        public static readonly Vector2 Shape_BoxSize_Default = new(
            EffectRules.Shape.BoxSize_X_Default,
            EffectRules.Shape.BoxSize_Y_Default);

        // One slot, two shapes: Index_ShapeHeight is a Cone's Height and a Circle's Aspect, with one
        // default to compare against - the two SDK constants must agree (pinned by a test).

        public const float Shape_Height_Default = EffectRules.Shape.ConeHeight_Default;

        public static readonly Vector2 Forces_StartVelocityMin_Default = new(
            EffectRules.Forces.StartVelocityMin_X_Default,
            EffectRules.Forces.StartVelocityMin_Y_Default);
        public static readonly Vector2 Forces_StartVelocityMax_Default = new(
            EffectRules.Forces.StartVelocityMax_X_Default,
            EffectRules.Forces.StartVelocityMax_Y_Default);
        public static readonly Vector3 Forces_OrbitalVelocity_Default = new(
            EffectRules.Forces.OrbitalVelocity_X_Default,
            EffectRules.Forces.OrbitalVelocity_Y_Default,
            EffectRules.Forces.OrbitalVelocity_Z_Default);
        public static readonly Vector2 Forces_LinearVelocity_Default = new(
            EffectRules.Forces.LinearVelocity_X_Default,
            EffectRules.Forces.LinearVelocity_Y_Default);
        public static readonly Vector3 Forces_OrbitalCenterOffset_Default = new(
            EffectRules.Forces.OrbitalCenterOffset_X_Default,
            EffectRules.Forces.OrbitalCenterOffset_Y_Default,
            EffectRules.Forces.OrbitalCenterOffset_Z_Default);
        public static readonly Vector2 Forces_LinearForce_Default = new(
            EffectRules.Forces.LinearForce_X_Default,
            EffectRules.Forces.LinearForce_Y_Default);

        public static readonly Color Color_A_Default = new(
            EffectRules.Color.A_R_Default,
            EffectRules.Color.A_G_Default,
            EffectRules.Color.A_B_Default,
            EffectRules.Color.A_A_Default);
        public static readonly Color Color_B_Default = new(
            EffectRules.Color.B_R_Default,
            EffectRules.Color.B_G_Default,
            EffectRules.Color.B_B_Default,
            EffectRules.Color.B_A_Default);
        public static readonly Vector2 Color_BySpeedRange_Default = new(
            EffectRules.Color.BySpeedRange_X_Default,
            EffectRules.Color.BySpeedRange_Y_Default);

        public static readonly Vector2 Scale_A_Default = new(
            EffectRules.Scale.A_X_Default,
            EffectRules.Scale.A_Y_Default);
        public static readonly Vector2 Scale_B_Default = new(
            EffectRules.Scale.B_X_Default,
            EffectRules.Scale.B_Y_Default);
        public static readonly Vector2 Scale_BySpeedRange_Default = new(
            EffectRules.Scale.BySpeedRange_X_Default,
            EffectRules.Scale.BySpeedRange_Y_Default);

        public static readonly Vector2 Angle_BySpeedRange_Default = new(
            EffectRules.Angle.BySpeedRange_X_Default,
            EffectRules.Angle.BySpeedRange_Y_Default);
    }
}
