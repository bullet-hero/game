using BH.SDK.Models;
using BH.SDK.Models.Primitives;
using BH.SDK.Services.Skins;
using BH.SDK.Utils;
using BH.Services.Shared.Avatars;
using NUnit.Framework;

namespace BH.Services.Shared.Tests
{
    /// <summary> <see cref="AvatarSkinBaking"/>: every part comes out unturned, drawing what it drew, with
    /// its triangles still front-facing. </summary>
    public class AvatarSkinBakingTests
    {
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TurnedAndMirroredParts_AreBakedIntoFrontFacingMeshes()
        {
            AvatarSkinShapes.TryGet("RightTriangle", out var triangle);
            var skin = new AvatarSkin { Id = AvatarSkinId.NewId() };
            skin.Parts[0] = new AvatarSkinPart(triangle, 0) { Rotation = 90f, Mirror = true };
            skin.Parts.Add(new AvatarSkinPart(triangle, 0) { Rotation = 90f, Mirror = true });
            skin.Parts.Add(new AvatarSkinPart(triangle, 0));

            var baked = AvatarSkinBaking.BakeTransforms(skin);

            Assert.AreEqual(1, baked.Meshes.Count, "the same turn of the same shape is baked once");
            Assert.AreEqual(baked.Parts[0].Shape, baked.Parts[1].Shape);
            Assert.AreEqual(triangle, baked.Parts[2].Shape, "an unturned part is left alone");
            foreach (var part in baked.Parts)
            {
                Assert.AreEqual(0f, part.Rotation);
                Assert.IsFalse(part.Mirror);
            }

            var mesh = baked.Meshes[0];
            for (var t = 0; t + 2 < mesh.Indices.Count; t += 3)
                Assert.Greater(ShapeGeometryUtils.SignedDoubleArea(mesh.Vertices[mesh.Indices[t]],
                    mesh.Vertices[mesh.Indices[t + 1]], mesh.Vertices[mesh.Indices[t + 2]]), 0f);
            Assert.AreEqual(90f, skin.Parts[0].Rotation, "the worn model is not touched");
        }
    }
}
