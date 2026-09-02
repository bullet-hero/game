using BH.SDK.Rules;
using UnityEngine;

// ReSharper disable InconsistentNaming

namespace BH.Core.Utils
{
    // BURST READS THIS TYPE, AND THAT IS THE WHOLE REASON IT IS NOT PART OF EffectGameStatic.
    // Touching one static field runs the WHOLE declaring type's static constructor, and Burst
    // executes that constructor at compile time - so a single `Shader.PropertyToID` sitting in it
    // fails every job in the assembly with BC1091 ("External and internal calls are not allowed
    // inside static constructors"), naming a member the job never reads. EffectMath reads these
    // defaults from inside BuildInstancesJob; EffectGameStatic's shader ids are main-thread only.
    // Keep the two apart: a default value belongs here, an engine handle belongs there.

    /// <summary>
    /// Default values of every effect property, mirrored from the SDK's <see cref="EffectRules"/>
    /// as engine vector types. The override mask compares against these, so a value equal to one
    /// is never pushed to the VFX graph.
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

        // ONE SLOT, TWO SHAPES. Index_ShapeHeight carries a Cone's Height and a Circle's Aspect,
        // and the override mask has exactly one default to compare against - so the two SDK
        // constants behind it have to agree, or one of the shapes would push a value the graph
        // already holds. Pinned by a test rather than left to whoever edits EffectRules next.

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
