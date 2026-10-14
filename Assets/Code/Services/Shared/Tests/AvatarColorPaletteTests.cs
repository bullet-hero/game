using System.Collections.Generic;
using BH.Services.Shared.Avatars;
using NUnit.Framework;

namespace BH.Services.Shared.Tests
{
    /// <summary> <see cref="AvatarColorPalette"/>: every swatch distinct and opaque, rows whole. </summary>
    public class AvatarColorPaletteTests
    {
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ThePalette_HasNoDuplicatesAndNoTransparency()
        {
            var colors = AvatarColorPalette.Colors;
            var seen = new HashSet<(float, float, float)>();

            Assert.Greater(colors.Count, 0);
            Assert.AreEqual(0, colors.Count % AvatarColorPalette.Rungs, "the swatch grid has whole rows");
            foreach (var color in colors)
            {
                Assert.AreEqual(1f, color.A);
                Assert.IsTrue(seen.Add((color.R, color.G, color.B)), $"{color.R} {color.G} {color.B} twice");
            }
        }
    }
}
