using System;
using BH.Core.Extensions;
using BH.SDK.Models;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Primitives.Resources;
using BH.SDK.Models.Values;
using BH.SDK.Rules;
using BH.SDK.Utils;
using BH.SDK.Validations;
using Unity.Mathematics;

namespace BH.Services.Shared.Avatars
{
    // Pure: the service registers a skin's own meshes and passes their ids in; nothing here touches a
    // registry or a file. The mask strides by 8, the runtime grid by its own width - converted here only.

    /// <summary> Turns an SDK skin into what the avatar draws. </summary>
    public static class AvatarSkinResolver
    {
        /// <summary> <paramref name="skin"/> resolved; <see cref="AvatarSkinState.Default"/> when it is not
        /// valid. <paramref name="meshIds"/> answers the id each of the skin's meshes was registered under;
        /// null keeps the skin's own ids. </summary>
        public static AvatarSkinState Resolve(AvatarSkin skin, Func<ShapeId, ShapeId> meshIds) =>
            AvatarSkinValidation.Validate(skin).Count > 0 ? AvatarSkinState.Default : ResolveUnchecked(skin, meshIds);

        /// <summary> <paramref name="skin"/> resolved as it is, for a skin still being edited: it only has to
        /// hold together - grid, cells, parts and colours agreeing - not be drawable as a body. </summary>
        public static AvatarSkinState ResolveUnchecked(AvatarSkin skin, Func<ShapeId, ShapeId> meshIds)
        {
            var state = new AvatarSkinState
            {
                backgroundTextureId = TextureResourceId.Null,
                colorBackground = Body(skin.Colors[0]),
                colorEyes = skin.Eyes.ToFloat4(),
                colorHands = skin.Hands.ToFloat4(),
                colorMoveEffect = skin.MoveEffect.ToFloat4(),
                colorDashEffect = skin.DashEffect.ToFloat4(),
                colorDamageEffect = skin.DamageEffect.ToFloat4(),
                colorShadow = Body(skin.Shadow),
                colorDashBody = Body(skin.DashBody),
                columns = (byte)skin.Columns,
                rows = (byte)skin.Rows,
                size = math.clamp(skin.Size, AvatarSkinRules.MinBodySize, AvatarSkinRules.MaxBodySize),
                elements = skin.Elements & AvatarSkinElements.All,
            };

            foreach (var color in skin.Colors) state.colors.Add(Body(color));

            foreach (var part in skin.Parts)
            {
                var shape = part.Shape;
                if (meshIds != null && IsOwnMesh(skin, part.Shape)) shape = meshIds(part.Shape);

                state.parts.Add(new AvatarSkinPartState
                {
                    shape = shape.IsEnabled() ? shape : ShapeId.Square.Fill,
                    color = (byte)part.Color,
                    rotation = part.Rotation,
                    mirror = part.Mirror,
                    scale = math.clamp(part.Scale, AvatarSkinRules.MinPartScale, AvatarSkinRules.MaxPartScale),
                });
            }

            for (var row = 0; row < skin.Rows; row++)
            for (var column = 0; column < skin.Columns; column++)
            {
                var rank = AvatarSkinMask.RankOf(skin.Mask, column, row);
                var part = rank < 0 ? -1 : skin.Cells.Count == 0 ? 0 : skin.Cells[rank];
                state.cellParts.Add((byte)(part + 1));
            }

            return state;
        }

        private static bool IsOwnMesh(AvatarSkin skin, ShapeId shape)
        {
            foreach (var mesh in skin.Meshes)
                if (mesh.Id == shape)
                    return true;
            return false;
        }

        private static float4 Body(Color4Value color)
        {
            var value = color.ToFloat4();
            value.w = math.max(value.w, AvatarSkinRules.MinBodyAlpha);
            return value;
        }
    }
}