using System;
using BH.SDK.Models.Primitives.Resources;
using Unity.Mathematics;

namespace BH.Services.Shared.Avatars
{
    [Serializable]
    public struct AvatarSkinState
    {
        public TextureResourceId backgroundTextureId;
        public float4 colorBackground;
        public float4 colorEyes;
        public float4 colorHands;
        public float4 colorMoveEffect;
        public float4 colorDashEffect;
        public float4 colorDamageEffect;
        public float4 colorShadow;

        public static AvatarSkinState Default = new()
        {
            backgroundTextureId = TextureResourceId.Square,
            colorBackground = new float4(0.5137255f, 0.7607844f, 0.9568628f, 1f),
            colorEyes = new float4(1f, 1f, 1f, 1f),
            colorHands = new float4(0.8039216f, 0.9254903f, 0.9529412f, 1f),
            colorMoveEffect = new float4(0f, 0.6f, 0.9568628f, 0.75f),
            colorDashEffect = new float4(0f, 0.3f, 0.9568628f, 0.75f),
            colorDamageEffect = new float4(1f, 0.3f, 0f, 0.8f),
            colorShadow = new float4(0f, 0f, 0f, 0.5f),
        };
    }
}