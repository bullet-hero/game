using System.Collections.Generic;
using BH.SDK.Models;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Values;
using BH.SDK.Rules;
using BH.SDK.Utils;
using BH.Services.Shared.Avatars;
using NUnit.Framework;

namespace BH.Services.Shared.Tests
{
    /// <summary> <see cref="AvatarSkinEditing"/>: every edit leaves the mask, the cells, the parts and the
    /// colours agreeing, so the skin stays drawable. </summary>
    public class AvatarSkinEditingTests
    {
        private static AvatarSkin Classic() => new() { Id = AvatarSkinId.NewId() };

        private static void AssertConsistent(AvatarSkin skin)
        {
            if (skin.Cells.Count > 0)
                Assert.AreEqual(AvatarSkinMask.Count(skin.Mask), skin.Cells.Count, "one cell entry per filled cell");
            foreach (var cell in skin.Cells) Assert.That(cell, Is.InRange(0, skin.Parts.Count - 1));
            foreach (var part in skin.Parts) Assert.That(part.Color, Is.InRange(0, skin.Colors.Count - 1));
            Assert.IsNull(AvatarSkinEditing.FirstError(skin));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void PaintAndErase_KeepTheCellsInMaskOrder()
        {
            var skin = Classic();
            var blue = AvatarSkinEditing.AddPart(skin, new AvatarSkinPart(ShapeId.Circle.Fill, 0));

            Assert.IsTrue(AvatarSkinEditing.Erase(skin, 2, 2));
            Assert.IsFalse(AvatarSkinEditing.Erase(skin, 2, 2));
            Assert.AreEqual(-1, AvatarSkinEditing.PartAt(skin, 2, 2));
            Assert.IsTrue(AvatarSkinEditing.Paint(skin, 2, 2, blue));
            Assert.IsTrue(AvatarSkinEditing.Paint(skin, 0, 4, blue));
            Assert.IsFalse(AvatarSkinEditing.Paint(skin, 0, 4, blue));
            Assert.IsFalse(AvatarSkinEditing.Paint(skin, 5, 0, blue), "outside the grid");

            for (var row = 0; row < skin.Rows; row++)
            for (var column = 0; column < skin.Columns; column++)
            {
                var expected = (column, row) is (2, 2) or (0, 4) ? blue : 0;
                Assert.AreEqual(expected, AvatarSkinEditing.PartAt(skin, column, row), $"{column},{row}");
            }

            AssertConsistent(skin);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Resize_KeepsWhatFits_AndClampsToTheRules()
        {
            var skin = Classic();
            var blue = AvatarSkinEditing.AddPart(skin, new AvatarSkinPart(ShapeId.Circle.Fill, 0));
            AvatarSkinEditing.Paint(skin, 1, 1, blue);

            AvatarSkinEditing.Resize(skin, 3, 3);
            Assert.AreEqual(9, AvatarSkinMask.Count(skin.Mask));
            Assert.AreEqual(blue, AvatarSkinEditing.PartAt(skin, 1, 1));
            AssertConsistent(skin);

            AvatarSkinEditing.Resize(skin, 99, 1);
            Assert.AreEqual(AvatarSkinRules.MaxGridSide, skin.Columns);
            Assert.AreEqual(AvatarSkinRules.MinGridSide, skin.Rows);
            Assert.AreEqual(9, AvatarSkinMask.Count(skin.Mask), "growing fills nothing");
            AssertConsistent(skin);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void RemovingAPartOrAColour_RemapsWhatPointedPastIt()
        {
            var skin = Classic();
            AvatarSkinEditing.AddColor(skin, new Color4Value(1f, 0f, 0f, 1f));
            AvatarSkinEditing.AddColor(skin, new Color4Value(0f, 1f, 0f, 1f));
            var middle = AvatarSkinEditing.AddPart(skin, new AvatarSkinPart(ShapeId.Circle.Fill, 1));
            var last = AvatarSkinEditing.AddPart(skin, new AvatarSkinPart(ShapeId.Circle.Fill, 2));
            AvatarSkinEditing.Paint(skin, 0, 0, middle);
            AvatarSkinEditing.Paint(skin, 1, 0, last);

            Assert.IsTrue(AvatarSkinEditing.RemovePart(skin, middle));
            Assert.AreEqual(0, AvatarSkinEditing.PartAt(skin, 0, 0), "its cells fall back to part 0");
            Assert.AreEqual(last - 1, AvatarSkinEditing.PartAt(skin, 1, 0));

            Assert.IsTrue(AvatarSkinEditing.RemoveColor(skin, 1));
            Assert.AreEqual(1, skin.Parts[last - 1].Color, "colour 2 became colour 1");
            AssertConsistent(skin);

            while (skin.Parts.Count > 1) AvatarSkinEditing.RemovePart(skin, 0);
            while (skin.Colors.Count > 1) AvatarSkinEditing.RemoveColor(skin, 0);
            Assert.IsFalse(AvatarSkinEditing.RemovePart(skin, 0), "a skin keeps one part");
            Assert.IsFalse(AvatarSkinEditing.RemoveColor(skin, 0), "a skin keeps one colour");
            AssertConsistent(skin);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Rotate_TurnsTheGridAndEveryPart_AndFourTurnsComeBack()
        {
            var skin = Classic();
            AvatarSkinEditing.Resize(skin, 5, 3);
            var blue = AvatarSkinEditing.AddPart(skin, new AvatarSkinPart(ShapeId.Circle.Fill, 0) { Rotation = 30f });
            AvatarSkinEditing.Paint(skin, 0, 0, blue);
            var before = BH.SDK.Services.Skins.AvatarSkinGenerator.GeometryKey(skin);

            AvatarSkinEditing.Rotate(skin, clockwise: false);
            Assert.AreEqual((3, 5), (skin.Columns, skin.Rows));
            Assert.AreEqual(blue, AvatarSkinEditing.PartAt(skin, 2, 0), "bottom-left goes bottom-right");
            Assert.AreEqual(120f, skin.Parts[blue].Rotation, 1e-4f);
            AssertConsistent(skin);

            AvatarSkinEditing.Rotate(skin, clockwise: true);
            Assert.AreEqual(before, BH.SDK.Services.Skins.AvatarSkinGenerator.GeometryKey(skin));

            for (var i = 0; i < 4; i++) AvatarSkinEditing.Rotate(skin, clockwise: false);
            Assert.AreEqual(before, BH.SDK.Services.Skins.AvatarSkinGenerator.GeometryKey(skin));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Rotate_BakesTheTurnIntoTheSkinsOwnMeshes_MirrorOrNot()
        {
            var skin = Classic();
            var triangle = new List<Vector2Value> { new(-0.5f, -0.5f), new(0.5f, -0.5f), new(0.5f, 0.5f) };
            var mesh = AvatarSkinEditing.AddMesh(skin, triangle, new List<int> { 0, 1, 2 });
            skin.Parts[0] = new AvatarSkinPart(mesh, 0);
            var mirrored = AvatarSkinEditing.AddPart(skin, new AvatarSkinPart(mesh, 0) { Mirror = true });
            AvatarSkinEditing.Paint(skin, 0, 0, mirrored);

            AvatarSkinEditing.Rotate(skin, clockwise: false);

            Assert.AreEqual(0f, skin.Parts[0].Rotation, "the turn is in the mesh, not stacked on the part");
            Assert.AreEqual(2, skin.Meshes.Count, "a mirrored user of the mesh needs its own turned copy");
            var plain = skin.Meshes.Find(candidate => candidate.Id == skin.Parts[0].Shape);
            var flipped = skin.Meshes.Find(candidate => candidate.Id == skin.Parts[mirrored].Shape);
            Assert.AreEqual(new Vector2Value(0.5f, -0.5f), plain.Vertices[0], "(-0.5, -0.5) turned a quarter left");
            Assert.AreEqual(new Vector2Value(-0.5f, 0.5f), flipped.Vertices[0], "and a quarter right under a mirror");
            AssertConsistent(skin);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Meshes_AreAdded_Replaced_AndDroppedWhenUnused()
        {
            var skin = Classic();
            var triangle = new List<Vector2Value> { new(-0.5f, -0.5f), new(0.5f, -0.5f), new(0f, 0.5f) };
            var id = AvatarSkinEditing.AddMesh(skin, triangle, new List<int> { 0, 1, 2 });
            var unused = AvatarSkinEditing.AddMesh(skin, triangle, new List<int> { 0, 1, 2 });
            skin.Parts[0].Shape = id;

            Assert.IsTrue(AvatarSkinEditing.ReplaceMesh(skin, id,
                new List<Vector2Value> { new(-0.5f, -0.5f), new(0.5f, -0.5f), new(0.5f, 0.5f) },
                new List<int> { 0, 1, 2 }));
            Assert.IsFalse(AvatarSkinEditing.ReplaceMesh(skin, ShapeId.NewId(), triangle, new List<int> { 0, 1, 2 }));
            Assert.AreEqual(1, AvatarSkinEditing.RemoveUnusedMeshes(skin));
            Assert.IsFalse(skin.Meshes.Exists(mesh => mesh.Id == unused));
            AssertConsistent(skin);

            while (skin.Meshes.Count < AvatarSkinRules.MaxMeshes)
                AvatarSkinEditing.AddMesh(skin, triangle, new List<int> { 0, 1, 2 });
            Assert.AreEqual(ShapeId.Null, AvatarSkinEditing.AddMesh(skin, triangle, new List<int> { 0, 1, 2 }));
        }
    }
}
