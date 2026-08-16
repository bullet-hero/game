using BH.GameEditor.Raw;
using BH.SDK.Models;
using BH.SDK.Models.Data;
using BH.SDK.Models.Keyframes;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using NUnit.Framework;

namespace BH.GameEditor.Tests
{
    // The structural half of Raw. Two of these pin decisions that look like details and are not: a
    // dictionary entry whose value does not carry its own key saves under one key and loads under
    // another (the key-dropping serializers), and picking "the property of the key's type" on a
    // RectObject would hit ParentObjectId as readily as ObjectId.

    [TestFixture]
    public class RawCollectionOpsTests
    {
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Append_AddsToTheEndOfAList()
        {
            var builder = new RawTreeBuilder();
            var target = new RectObject();
            var positions = Member(builder, target, "Positions");

            Assert.IsTrue(RawCollectionOps.TryAppend(positions, new PosKey(), out var error), error);
            Assert.AreEqual(1, target.Positions.Count);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Remove_DropsTheAddressedItem()
        {
            var builder = new RawTreeBuilder();
            var target = new RectObject();
            var kept = new PosKey { Frame = 1 };
            target.Positions.Add(new PosKey { Frame = 0 });
            target.Positions.Add(kept);

            var positions = Member(builder, target, "Positions");
            builder.ExpandChunk(positions, RawRules.ChildrenChunk);

            Assert.IsTrue(RawCollectionOps.TryRemove(positions.Children[0], out var error), error);
            Assert.AreEqual(1, target.Positions.Count);
            Assert.AreSame(kept, target.Positions[0]);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void MintKey_TakesTheNextObjectIdFromTheLevelCounter()
        {
            var builder = new RawTreeBuilder();
            var level = new Level();
            var objects = Objects(builder, level);

            var before = level.Settings.ObjectIdCounter;
            Assert.IsTrue(RawCollectionOps.TryMintKey(objects, level, out var key, out var error), error);
            Assert.AreEqual(new ObjectId(before), key);
            Assert.AreEqual(before + 1, level.Settings.ObjectIdCounter);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Insert_WritesTheKeyIntoTheValuesOwnIdProperty()
        {
            var builder = new RawTreeBuilder();
            var level = new Level();
            var objects = Objects(builder, level);
            var inserted = new RectObject();

            Assert.IsTrue(RawCollectionOps.TryInsert(objects, new ObjectId(7), inserted, out var error), error);
            Assert.AreEqual(new ObjectId(7), inserted.ObjectId, "an entry that does not carry its key reloads elsewhere");
            Assert.AreEqual(ObjectId.Null, inserted.ParentObjectId, "ParentObjectId is the same type and must stay alone");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Insert_RefusesATakenKey()
        {
            var builder = new RawTreeBuilder();
            var level = new Level();
            var existing = new RectObject { ObjectId = new ObjectId(3) };
            level.Game.Objects.Add(existing.ObjectId, existing);
            var objects = Objects(builder, level);

            Assert.IsFalse(RawCollectionOps.TryInsert(objects, new ObjectId(3), new RectObject(), out var error));
            Assert.IsNotNull(error);
            Assert.AreEqual(1, level.Game.Objects.Count);
        }

        // A theme's colour matrix is a fixed 64-slot array - its length is part of the format, so
        // there is no "add one more" that the format has a shape for.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Arrays_RefuseToGrowOrShrink()
        {
            var builder = new RawTreeBuilder();
            var theme = new ThemeData();
            var matrix = Member(builder, theme, "Matrix");
            builder.ExpandChunk(matrix, RawRules.ChildrenChunk);

            Assert.AreEqual(RawNodeKind.List, matrix.Kind);
            Assert.IsFalse(RawCollectionOps.TryAppend(matrix, null, out var appendError));
            Assert.IsNotNull(appendError);
            Assert.IsFalse(RawCollectionOps.TryRemove(matrix.Children[0], out var removeError));
            Assert.IsNotNull(removeError);
        }

        private static RawNode Member(RawTreeBuilder builder, object owner, string name)
        {
            var root = builder.BuildRoot("root", "root", owner);
            builder.ExpandChunk(root, RawRules.ChildrenChunk);
            foreach (var child in root.Children)
            {
                if (child.Name == name) return child;
            }
            Assert.Fail($"no member named {name}");
            return null;
        }

        private static RawNode Objects(RawTreeBuilder builder, Level level)
        {
            var root = builder.BuildRoot(RawRules.LevelRootName, RawRules.LevelRootPath, level);
            builder.ExpandChunk(root, RawRules.ChildrenChunk);

            RawNode game = null;
            foreach (var child in root.Children)
            {
                if (child.Name == "Game") game = child;
            }
            Assert.IsNotNull(game);

            builder.ExpandChunk(game, RawRules.ChildrenChunk);
            foreach (var child in game.Children)
            {
                if (child.Name == "Objects") return child;
            }
            Assert.Fail("no Objects member");
            return null;
        }
    }
}
