using BH.SDK.Models;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Primitives.Resources;
using Unity.Collections;
using Unity.Mathematics;

namespace BH.Services.Shared.Avatars
{
    // The resolved skin, never a file: AvatarSkinResolver builds it from an SDK AvatarSkin. The body wants a
    // mesh, a VFX Graph particle wants an image: two fields, not one.

    /// <summary> One part of a resolved skin: the shape a cell draws and how. </summary>
    public struct AvatarSkinPartState
    {
        public ShapeId shape;

        /// <summary> An index into <see cref="AvatarSkinState.colors"/>. </summary>
        public byte color;

        public float rotation;
        public bool mirror;
        public float scale;
    }

    // Halves: AvatarSkinRules.MaxParts looks must fit AvatarData's 512-byte list, and AvatarData is
    // copied every frame.

    /// <summary> What a cell is drawn with every frame, per part. The shape itself is set once, in
    /// LevelState. </summary>
    public struct AvatarCellLook
    {
        /// <summary> Radians. </summary>
        public half rotation;
        public half scale;
        public byte color;
        public bool mirror;
    }

    /// <summary> A skin as the avatar draws it: the grid, its parts and every colour. </summary>
    public struct AvatarSkinState
    {
        /// <summary> Image the move/dash/damage particle effects draw with. Null by default - the
        /// game ships no texture of its own, so a skin only carries one if a level supplies it.
        /// </summary>
        public TextureResourceId backgroundTextureId;

        /// <summary> Colour 0 - the body's colour where one colour is drawn for all of it. </summary>
        public float4 colorBackground;

        public float4 colorEyes;
        public float4 colorHands;
        public float4 colorMoveEffect;
        public float4 colorDashEffect;
        public float4 colorDamageEffect;
        public float4 colorShadow;

        /// <summary> What the body is tinted towards while dashing. Zero means "not set". </summary>
        public float4 colorDashBody;

        /// <summary> Cells across and up the body grid. </summary>
        public byte columns;

        public byte rows;

        /// <summary> The body's drawn size against the classic one; the collider ignores it. </summary>
        public float size;

        /// <summary> Per cell in grid order (index 0 bottom-left): 0 is empty, else the part index + 1.
        /// </summary>
        public FixedList128Bytes<byte> cellParts;

        // A ShapeId is a 16-byte Guid, so AvatarSkinRules.MaxParts parts need the 4096 list.

        public FixedList4096Bytes<AvatarSkinPartState> parts;

        /// <summary> The body colours a part picks by index. </summary>
        public FixedList512Bytes<float4> colors;

        /// <summary> Which parts of the avatar besides the grid are drawn. </summary>
        public AvatarSkinElements elements;

        /// <summary> How many cells are filled - what health is counted out of. </summary>
        public int FilledCount
        {
            get
            {
                var count = 0;
                for (var i = 0; i < cellParts.Length; i++)
                    if (cellParts[i] != 0)
                        count++;
                return count;
            }
        }

        /// <summary> Whether the skin draws <paramref name="element"/>. </summary>
        public bool Has(AvatarSkinElements element) => (elements & element) == element;

        /// <summary> <see cref="colorDashBody"/>, or the default's when this skin never set one. </summary>
        public float4 GetDashBody() => math.any(colorDashBody != float4.zero) ? colorDashBody : Default.colorDashBody;

        private static AvatarSkinState? _default;

        /// <summary> The classic avatar, resolved once. </summary>
        public static AvatarSkinState Default =>
            _default ??= AvatarSkinResolver.Resolve(AvatarSkinBuiltins.Classic, null);
    }
}