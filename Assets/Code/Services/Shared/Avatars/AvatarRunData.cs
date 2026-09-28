using System;
using BH.SDK;
using BH.Shared;
using Unity.Mathematics;
using UnityEngine;

namespace BH.Services.Shared.Avatars
{
    [Serializable]
    public struct AvatarRunData
    {
        public AvatarShowMask showMask;
        [Header("Core")] public float2 avatarPosition;
        public float avatarAngle;
        public float avatarScale;

        public float backgroundSquish;

        // AN EYE CLOSES BY SQUASHING ITSELF, so these two carry what four eyelid amounts used to -
        // see EyeOpennessMath for why the lids are gone. The vertical scale doubles as the eye's
        // openness and is what fades its text out with it: the text is the eye's pupil (emoji are
        // coming), and a pupil floating over a shut eye is exactly what the lids used to cover.
        [Header("Eyes")] public float2 eyesPosition;
        public float eyesAngle;
        public float2 eyesScale;
        public float2 leftEyeScale;
        public float2 leftEyePosition;
        public float2 rightEyeScale;
        public float2 rightEyePosition;
        public string leftEyeText;
        public string rightEyeText;
        [Header("Hands")] public float handsAngle;
        [Space] public float2 leftHandPosition;
        public float leftHandAngle;
        public float leftHandScale;
        public float leftHandSquish;
        [Space] public float2 rightHandPosition;
        public float rightHandAngle;
        public float rightHandScale;
        public float rightHandSquish;
        [Header("Shadows")] public float2 backgroundShadowOffset;
        [Header("Effects")] public bool renderMoveEffect;
        public float2 moveEffectStartVelocityMin;
        public float2 moveEffectStartVelocityMax;
        public float2 moveEffectScales;
        [Space] public bool renderDashEffect;

        /// <summary> How far the body is tinted towards the skin's dash colour, in [0, 1]. </summary>
        public float dashTint;
        public float2 dashEffectStartVelocityMin;
        public float2 dashEffectStartVelocityMax;
        public float2 dashEffectScales;
        [Space] public bool renderDamageEffect;
        public float2 damageEffectPosition;

        // COLOURS RATHER THAN A SKIN REFERENCE, because all three of these change per frame and the
        // skin does not: the hitbox ring dims a segment per life spent and rides the opacity
        // setting, and both sweeps fade as they travel. AvatarData.SetSkin writes the colours that
        // are CONSTANT for a run; these are the ones that are not.
        //
        // Segment POSITIONS are absent on purpose - they are HitboxRingMath.SegmentPosition of the
        // index and the count, and twenty float2s of cached rim would be twenty numbers that can
        // disagree with the radius they are supposed to be on.

        // WHOLENESS IS THE SHELL, NOT THE HEALTH. It is DERIVED from health (AvatarController eases
        // it towards the life fraction) rather than equal to it, because the shell has to animate:
        // a body that lost a quarter of itself between two frames reads as a glitch, and the way
        // back reads as nothing at all unless it takes its time.
        [Header("Body")] public float wholeness;
        public uint shatterSeed;
        public bool shatterEffect;
        [Header("Hitbox ring")] public int hitboxSegmentCount;
        public int hitboxLitCount;
        public float hitboxSegmentSize;
        public float4 hitboxLitColor;
        public float4 hitboxDimColor;
        [Header("Rings")] public bool renderShieldRing;
        public float shieldRingRadius;
        public float4 shieldRingColor;
        [Space] public bool renderPingRing;
        public float pingRingRadius;
        public float4 pingRingColor;
        [Header("Texts")] public float2 textsPosition;
        public float textsAngle;
        public float2 textsScale;
        public string textLeftTop;
        public string textRightTop;
        public string textLeftBottom;
        public string textRightBottom;

        public static AvatarRunData Default => new()
        {
            showMask = (AvatarShowMask)int.MaxValue,

            avatarPosition = defaults.position,
            avatarAngle = defaults.rotation,
            avatarScale = defaults.scaleUniform,
            backgroundSquish = 0f,

            eyesPosition = defaults.position,
            eyesAngle = defaults.rotation,
            eyesScale = defaults.scale,
            leftEyeScale = defaults.scale,
            leftEyePosition = defaults.position,
            rightEyeScale = defaults.scale,
            rightEyePosition = defaults.position,
            leftEyeText = string.Empty,
            rightEyeText = string.Empty,

            handsAngle = defaults.rotation,
            leftHandPosition = new float2(-0.57f, -0.256f),
            leftHandAngle = math.radians(30f),
            leftHandScale = 0.25f,
            leftHandSquish = 0f,
            rightHandPosition = new float2(0.57f, -0.256f),
            rightHandAngle = math.radians(-30f),
            rightHandScale = 0.25f,
            rightHandSquish = 0f,

            backgroundShadowOffset = float2.zero,

            renderMoveEffect = false,
            moveEffectStartVelocityMin = float2.zero,
            moveEffectStartVelocityMax = float2.zero,
            moveEffectScales = new float2(3f, 1f),

            renderDashEffect = false,
            dashTint = 0f,
            dashEffectStartVelocityMin = float2.zero,
            dashEffectStartVelocityMax = float2.zero,
            dashEffectScales = new float2(3f, 1f),

            renderDamageEffect = false,
            damageEffectPosition = float2.zero,

            wholeness = 1f,
            shatterSeed = 0u,
            shatterEffect = true,

            hitboxSegmentCount = 0,
            hitboxLitCount = 0,
            hitboxSegmentSize = 0f,
            hitboxLitColor = AvatarRingStyle.HitboxLit,
            hitboxDimColor = AvatarRingStyle.HitboxDim,

            renderShieldRing = false,
            shieldRingRadius = RingSweepMath.ShieldStartRadius,
            shieldRingColor = AvatarRingStyle.Shield,

            renderPingRing = false,
            pingRingRadius = RingSweepMath.PingStartRadius,
            pingRingColor = AvatarRingStyle.Ping,

            textsPosition = defaults.position,
            textsAngle = defaults.rotation,
            textsScale = defaults.scale,
            textLeftTop = string.Empty,
            textRightTop = string.Empty,
            textLeftBottom = string.Empty,
            textRightBottom = string.Empty,
        };
    }
}