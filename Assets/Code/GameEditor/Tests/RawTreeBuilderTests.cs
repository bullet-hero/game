using System.Collections.Generic;
using BH.GameEditor.Raw;
using BH.SDK.Models;
using BH.SDK.Models.Keyframes;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using NUnit.Framework;

namespace BH.GameEditor.Tests
{
    // Driven against the real Level model rather than a stand-in on purpose: the whole claim of this
    // builder is "what Raw shows is what the file holds", and a hand-written fixture would let that
    // claim stay true about the fixture and quietly stop being true about the format.

    [TestFixture]
    public class RawTreeBuilderTests
    {
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void BuildRoot_StartsCollapsedAndUnexpanded()
        {
            var builder = new RawTreeBuilder();
            var root = builder.BuildRoot(RawRules.LevelRootName, RawRules.LevelRootPath, new Level());

            Assert.AreEqual(RawNodeKind.Object, root.Kind);
            Assert.IsFalse(root.Expanded, "a fresh tree shows two roots and nothing else");
            Assert.IsNull(root.Children);
            Assert.AreEqual(0, root.Depth);
            Assert.AreEqual(RawRules.LevelRootPath, root.Path);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void ExpandChunk_ListsJsonMembersInNameOrder()
        {
            var builder = new RawTreeBuilder();
            var root = builder.BuildRoot(RawRules.LevelRootName, RawRules.LevelRootPath, new Level());

            var added = builder.ExpandChunk(root, RawRules.ChildrenChunk);

            Assert.AreEqual(5, added);
            Assert.AreEqual(new[] { "Audio", "Game", "Hints", "Resources", "Settings" }, NamesOf(root.Children));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void ExpandChunk_HandsOutOneChunkAtATime()
        {
            var builder = new RawTreeBuilder();
            var root = builder.BuildRoot(RawRules.LevelRootName, RawRules.LevelRootPath, new Level());

            Assert.AreEqual(2, builder.ExpandChunk(root, 2));
            Assert.IsTrue(root.HasMore);
            Assert.AreEqual(2, builder.ExpandChunk(root, 2));
            Assert.IsTrue(root.HasMore);
            Assert.AreEqual(1, builder.ExpandChunk(root, 2), "the last chunk is only as big as what is left");
            Assert.IsFalse(root.HasMore);
            Assert.AreEqual(0, builder.ExpandChunk(root, 2), "a fully loaded node adds nothing more");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Member_PathUsesJsonNamesNotCsharpOnes()
        {
            var builder = new RawTreeBuilder();
            var root = builder.BuildRoot(RawRules.LevelRootName, RawRules.LevelRootPath, new Level());
            builder.ExpandChunk(root, RawRules.ChildrenChunk);

            var game = Find(root, "Game");
            Assert.AreEqual(RawRules.LevelRootPath + "." + Names.Game, game.Path);
        }

        // A struct property must never unfold: reflection writing into a nested struct writes into a
        // boxed copy and the edit disappears without a word.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void ValueTypes_AreLeaves()
        {
            var builder = new RawTreeBuilder();
            var node = builder.BuildRoot("obj", "obj", new RectObject());
            builder.ExpandChunk(node, RawRules.ChildrenChunk);

            Assert.AreEqual(RawNodeKind.Leaf, Find(node, "Span").Kind, "FrameSpan is a struct");
            Assert.AreEqual(RawNodeKind.Leaf, Find(node, "Layer").Kind);
            Assert.AreEqual(RawNodeKind.Leaf, Find(node, "ObjectId").Kind);
            Assert.AreEqual(RawNodeKind.Leaf, Find(node, "Name").Kind, "string is a leaf, not an object");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void CollectionKinds_AreRecognized()
        {
            var builder = new RawTreeBuilder();
            var level = new Level();
            var root = builder.BuildRoot(RawRules.LevelRootName, RawRules.LevelRootPath, level);
            builder.ExpandChunk(root, RawRules.ChildrenChunk);

            var game = Find(root, "Game");
            builder.ExpandChunk(game, RawRules.ChildrenChunk);
            Assert.AreEqual(RawNodeKind.Dictionary, Find(game, "Objects").Kind);

            var objectNode = builder.BuildRoot("obj", "obj", new RectObject());
            builder.ExpandChunk(objectNode, RawRules.ChildrenChunk);
            Assert.AreEqual(RawNodeKind.List, Find(objectNode, "Positions").Kind);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void ListItems_AreIndexedAndReadBack()
        {
            var builder = new RawTreeBuilder();
            var target = new RectObject();
            target.Positions.Add(new PosKey());
            target.Positions.Add(new PosKey());

            var objectNode = builder.BuildRoot("obj", "obj", target);
            builder.ExpandChunk(objectNode, RawRules.ChildrenChunk);

            var positions = Find(objectNode, "Positions");
            builder.ExpandChunk(positions, RawRules.ChildrenChunk);

            Assert.AreEqual(2, positions.Children.Count);
            Assert.AreEqual("obj." + Names.Position + "[1]", positions.Children[1].Path);
            Assert.AreSame(target.Positions[1], positions.Children[1].Read());
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void DictionaryItems_AreKeyedAndReadBack()
        {
            var builder = new RawTreeBuilder();
            var level = new Level();
            var first = new RectObject { ObjectId = new ObjectId(1) };
            level.Game.Objects.Add(first.ObjectId, first);

            var root = builder.BuildRoot(RawRules.LevelRootName, RawRules.LevelRootPath, level);
            builder.ExpandChunk(root, RawRules.ChildrenChunk);
            var game = Find(root, "Game");
            builder.ExpandChunk(game, RawRules.ChildrenChunk);
            var objects = Find(game, "Objects");
            builder.ExpandChunk(objects, RawRules.ChildrenChunk);

            Assert.AreEqual(1, objects.Children.Count);
            Assert.AreEqual(RawSlot.DictItem, objects.Children[0].Slot);
            Assert.AreSame(first, objects.Children[0].Read());
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Invalidate_ForgetsEverythingBelow()
        {
            var builder = new RawTreeBuilder();
            var root = builder.BuildRoot(RawRules.LevelRootName, RawRules.LevelRootPath, new Level());
            builder.ExpandChunk(root, RawRules.ChildrenChunk);
            root.Expanded = true;

            RawTreeBuilder.Invalidate(root);

            Assert.IsNull(root.Children);
            Assert.AreEqual(0, root.LoadedCount);
            Assert.AreEqual(0, root.TotalCount);
            Assert.IsFalse(root.Expanded);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Write_LandsOnTheModel()
        {
            var builder = new RawTreeBuilder();
            var target = new RectObject();
            var objectNode = builder.BuildRoot("obj", "obj", target);
            builder.ExpandChunk(objectNode, RawRules.ChildrenChunk);

            Assert.IsTrue(Find(objectNode, "Layer").Write(42));
            Assert.AreEqual(42, target.Layer);
        }

        private static RawNode Find(RawNode parent, string name)
        {
            foreach (var child in parent.Children)
            {
                if (child.Name == name) return child;
            }
            Assert.Fail($"no member named {name}");
            return null;
        }

        private static string[] NamesOf(IReadOnlyList<RawNode> nodes)
        {
            var names = new string[nodes.Count];
            for (var i = 0; i < nodes.Count; i++)
                names[i] = nodes[i].Name;
            return names;
        }
    }
}
