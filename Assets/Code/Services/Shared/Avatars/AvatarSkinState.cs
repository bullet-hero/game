using System;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Primitives.Resources;
using BH.Shared.Primitives;
using Unity.Mathematics;
using UnityEngine;

namespace BH.Services.Shared.Avatars
{
    // The body wants a mesh, a VFX Graph particle wants an image: two fields, not one.

    [Serializable]
    public struct AvatarSkinState
    {
        // The body has no shape field: it is a grid of cells, which only a square can be cut into.

        /// <summary> Image the move/dash/damage particle effects draw with. Null by default - the
        /// game ships no texture of its own, so a skin only carries one if a level supplies it.
        /// </summary>
        public TextureResourceId backgroundTextureId;
        public float4 colorBackground;
        public float4 colorEyes;
        public float4 colorHands;
        public float4 colorMoveEffect;
        public float4 colorDashEffect;
        public float4 colorDamageEffect;
        public float4 colorShadow;

        // The body tint during a dash (OKLab, derivation in AVATAR_HUD_HISTORY.md). A skin written before
        // this field reads zero, and GetDashBody answers the default then.

        /// <summary> What the body is tinted towards while dashing. Zero means "not set". </summary>
        public float4 colorDashBody;

        /// <summary> <see cref="colorDashBody"/>, or the default's when this skin never set one. </summary>
        public float4 GetDashBody() => math.any(colorDashBody != float4.zero) ? colorDashBody : Default.colorDashBody;

        // The asset's values (it overrides this whole struct; three initializers had drifted). The damage and
        // dash-trail colours are derived in OKLab: Docs/Issues/AVATAR_HUD_HISTORY.md

        // Damage colour against pure red and against the body: see Docs/Issues/AVATAR_HUD_HISTORY.md

        public static AvatarSkinState Default = new()
        {
            backgroundTextureId = TextureResourceId.Null,
            colorBackground = new float4(0.5137255f, 0.7607844f, 0.9568628f, 1f),
            colorEyes = new float4(1f, 1f, 1f, 1f),
            colorHands = new float4(0.8039216f, 0.9254903f, 0.9529412f, 1f),
            colorMoveEffect = new float4(0f, 0.6f, 0.9568628f, 0.6f),
            colorDashEffect = new float4(0.162f, 0.422f, 1f, 0.6f),
            colorDamageEffect = new float4(1f, 0.269f, 0.209f, 0.8f),
            colorShadow = new float4(0f, 0f, 0f, 0.5f),
            colorDashBody = new float4(0.4708f, 0.6752f, 0.9773f, 1f),
        };
    }
}
