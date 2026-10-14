using System;
using System.Collections.Generic;
using BH.SDK.Models;
using BH.SDK.Models.Primitives;
using BH.SDK.Services.Skins;
using BH.Services.Shared.Avatars;
using NUnit.Framework;

namespace BH.Services.Shared.Tests
{
    /// <summary> <see cref="AvatarSkinRandom"/>: a made skin is drawable, never the classic one, and coloured
    /// only from the palette. </summary>
    public class AvatarSkinRandomTests
    {
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AMadeSkin_IsAPresetOtherThanClassic_InPaletteColours()
        {
            var presets = new List<AvatarSkin> { AvatarSkinBuiltins.Classic };
            presets.AddRange(AvatarSkinPresets.Build());
            var palette = new HashSet<(float, float, float)>();
            foreach (var color in AvatarColorPalette.Colors) palette.Add((color.R, color.G, color.B));

            var random = new Random(7);
            for (var i = 0; i < 50; i++)
            {
                var skin = AvatarSkinRandom.Make(presets, random);
                skin.Id = AvatarSkinId.NewId();

                Assert.IsNull(AvatarSkinEditing.FirstError(skin), $"skin {i}");
                Assert.IsFalse(skin.Columns == AvatarSkin.ClassicSide && skin.Rows == AvatarSkin.ClassicSide &&
                               skin.Meshes.Count == 0 && skin.Parts.Count == 1 &&
                               skin.Parts[0].Shape == ShapeId.Square.Fill, $"skin {i} is the classic body");
                foreach (var color in skin.Colors)
                    Assert.IsTrue(palette.Contains((color.R, color.G, color.B)), $"skin {i}: an off-palette colour");
            }
        }
    }
}
