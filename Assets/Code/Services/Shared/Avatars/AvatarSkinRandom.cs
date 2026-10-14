using System;
using System.Collections.Generic;
using BH.SDK.Models;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Values;

namespace BH.Services.Shared.Avatars
{
    // Colours come off the palette's hue rows, never at random RGB: one hue at a middle rung for the body,
    // the rim a rung deeper or a neighbouring hue, a third colour paler or opposite. Always a readable pair.

    /// <summary> A new skin made from chance: a preset's geometry in a palette colour scheme. </summary>
    public static class AvatarSkinRandom
    {
        private const int Hues = 12;

        // Above this luma white eyes stop reading against the body, so they turn dark.
        private const float PaleBody = 0.7f;
        private static readonly Color4Value DarkEyes = new(0.1f, 0.1f, 0.12f, 1f);

        /// <summary> A random preset of <paramref name="presets"/> other than Classic, in random colours. The
        /// id and name are left for whoever writes it. </summary>
        public static AvatarSkin Make(IReadOnlyList<AvatarSkin> presets, Random random)
        {
            var candidates = new List<AvatarSkin>(presets.Count);
            foreach (var preset in presets)
                if (preset != null && preset.Id != AvatarSkinId.Classic)
                    candidates.Add(preset);

            var skin = candidates.Count > 0 ? candidates[random.Next(candidates.Count)].Copy() : new AvatarSkin();
            skin.Id = AvatarSkinId.Null;
            skin.Name = null;
            Recolor(skin, random);
            return skin;
        }

        /// <summary> Gives <paramref name="skin"/> a random colour scheme for as many colours as it has, and
        /// eyes that read against it; the hands, trails and dash tint follow. </summary>
        public static void Recolor(AvatarSkin skin, Random random)
        {
            var palette = AvatarColorPalette.Colors;
            var hue = random.Next(Hues);
            var rung = 1 + random.Next(2);

            var scheme = new List<Color4Value>
            {
                Swatch(hue, rung),
                random.Next(2) == 0 ? Swatch(hue, rung - 1) : Swatch((hue + (random.Next(2) == 0 ? 1 : Hues - 1)) % Hues, rung),
                random.Next(2) == 0 ? Swatch(hue, rung + 1) : Swatch((hue + Hues / 2) % Hues, rung),
            };

            var count = Math.Max(1, skin.Colors.Count);
            skin.Colors = new List<Color4Value>(count);
            for (var i = 0; i < count; i++)
                skin.Colors.Add(i < scheme.Count ? scheme[i] : palette[random.Next(Hues * AvatarColorPalette.Rungs)].Copy());

            var body = skin.Colors[0];
            var luma = 0.299f * body.R + 0.587f * body.G + 0.114f * body.B;
            skin.Eyes = luma > PaleBody ? DarkEyes.Copy() : AvatarSkinDefaults.Eyes();
            AvatarSkinDerivation.FromColors(skin);

            Color4Value Swatch(int h, int r) => palette[h * AvatarColorPalette.Rungs + r].Copy();
        }
    }
}
