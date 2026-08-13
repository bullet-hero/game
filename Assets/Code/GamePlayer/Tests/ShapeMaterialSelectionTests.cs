using BH.Core.Models.Groups;
using BH.GamePlayer.Jobs;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Primitives.Resources;
using BH.Shared;
using NUnit.Framework;
using Unity.Mathematics;

namespace BH.GamePlayer.Tests
{
    // The pool an object lives in and the material it draws with are two decisions taken in two
    // different jobs off ONE verdict, and nothing downstream reconciles them. A shape sitting in the
    // opaque pool while drawing through the transparent material is worse off than before the split
    // existed - no ZWrite to reject fragments with, and no DepthSorted_Tag to order it either - so
    // the agreement is pinned here rather than left to a visual check.

    public class ShapeMaterialSelectionTests
    {
        private static readonly TextureResourceId Texture = TextureResourceId.Square;
        private const int TransparentMaterial = 11;
        private const int OpaqueMaterial = 22;
        private const int NullMaterial = 33;

        private static ShapeInstancesGroup MakeGroup(bool registerOpaqueMaterial)
        {
            var group = new ShapeInstancesGroup(8, 32, 8, 8);
            group.ResourceId2MaterialId.Add(Texture, TransparentMaterial);
            if (registerOpaqueMaterial) group.ResourceId2MaterialIdOpaque.Add(Texture, OpaqueMaterial);
            return group;
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetMaterialId_OpaqueVerdict_UsesOpaqueMaterial()
        {
            using var group = MakeGroup(registerOpaqueMaterial: true);
            var objectId = new ObjectId(1);
            group.Shaders.Add(objectId, true);

            Assert.AreEqual(OpaqueMaterial, BuildInstancesJob.GetMaterialId(group, objectId, Texture));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetMaterialId_TransparentVerdict_UsesTransparentMaterial()
        {
            using var group = MakeGroup(registerOpaqueMaterial: true);
            var objectId = new ObjectId(1);
            group.Shaders.Add(objectId, false);

            Assert.AreEqual(TransparentMaterial, BuildInstancesJob.GetMaterialId(group, objectId, Texture));
        }

        // An inframe object (editor overlay) never gets a Shaders entry through this path at all,
        // and a missing verdict must read as transparent rather than throw inside a job.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetMaterialId_NoVerdict_UsesTransparentMaterial()
        {
            using var group = MakeGroup(registerOpaqueMaterial: true);

            Assert.AreEqual(TransparentMaterial, BuildInstancesJob.GetMaterialId(group, new ObjectId(9), Texture));
        }

        // A user texture registers no opaque material (see TextureRegistry). Losing early-Z is the
        // intended cost; not drawing at all would not be.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetMaterialId_OpaqueVerdictWithoutOpaqueMaterial_FallsBackToTransparent()
        {
            using var group = MakeGroup(registerOpaqueMaterial: false);
            var objectId = new ObjectId(1);
            group.Shaders.Add(objectId, true);

            Assert.AreEqual(TransparentMaterial, BuildInstancesJob.GetMaterialId(group, objectId, Texture));
        }

        // A level's own texture whose file failed to load registers no material at all, while every
        // object that used it still carries its id into the frame. This runs inside a job, so the
        // alternative to a fallback is taking the frame down with an unhandled exception.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetMaterialId_UnregisteredTexture_FallsBackToNullTexture()
        {
            using var group = MakeGroup(registerOpaqueMaterial: true);
            group.ResourceId2MaterialId.Add(TextureResourceId.Null, NullMaterial);
            var objectId = new ObjectId(1);
            group.Shaders.Add(objectId, false);

            Assert.AreEqual(NullMaterial, BuildInstancesJob.GetMaterialId(group, objectId, new TextureResourceId(-7)));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetMaterialId_UnregisteredTextureAndNoNullTexture_ReturnsZero()
        {
            using var group = MakeGroup(registerOpaqueMaterial: true);

            Assert.AreEqual(0, BuildInstancesJob.GetMaterialId(group, new ObjectId(1), new TextureResourceId(-7)));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetDefaultUV_RegisteredTexture_ReturnsItsRect()
        {
            using var group = MakeGroup(registerOpaqueMaterial: true);
            var uv = new float4(0.25f, 0.5f, 0.125f, 0.75f);
            group.ResourceId2DefaultUV.Add(Texture, uv);

            Assert.AreEqual(uv, BuildInstancesJob.GetDefaultUV(group, Texture));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetDefaultUV_UnregisteredTexture_ReturnsFullCell()
        {
            using var group = MakeGroup(registerOpaqueMaterial: true);

            Assert.AreEqual(defaults.uv, BuildInstancesJob.GetDefaultUV(group, new TextureResourceId(-7)));
        }
    }
}
