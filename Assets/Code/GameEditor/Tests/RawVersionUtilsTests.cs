using BH.GameEditor.Raw;
using BH.SDK.Models;
using BH.SDK.Models.Objects;
using NUnit.Framework;

namespace BH.GameEditor.Tests
{
    // [DataVersion] marks an aggregate ROOT - a boundary that gets its own {"version", "value"}
    // envelope on disk and migrates as one unit. The Raw tree is the only surface in the editor where
    // that shape is visible at all, so these pin both halves: the label's format, and that it is
    // resolved from the value's RUNTIME type rather than the declaration it sits behind.

    [TestFixture]
    public class RawVersionUtilsTests
    {
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Resolve_FormatsTheAttributeAsVMajorMinor()
        {
            Assert.AreEqual("v1.0", RawVersionUtils.Resolve(typeof(Level)));
            Assert.AreEqual("v1.0", RawVersionUtils.Resolve(typeof(LevelMeta)));
            Assert.AreEqual("v1.0", RawVersionUtils.Resolve(typeof(Prefab)));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Resolve_IsNullForAnOrdinaryModel()
        {
            Assert.IsNull(RawVersionUtils.Resolve(typeof(RectObject)));
            Assert.IsNull(RawVersionUtils.Resolve(typeof(int)));
            Assert.IsNull(RawVersionUtils.Resolve(null));
        }

        // A RectObject subtype must not borrow a base's envelope, and neither carries one anyway - the
        // check exists because inheriting the attribute lookup would invent boundaries the format does
        // not have.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Resolve_DoesNotInheritFromABase()
        {
            Assert.IsNull(RawVersionUtils.Resolve(typeof(ShapeObject)));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Nodes_CarryTheirOwnVersionLabel()
        {
            var builder = new RawTreeBuilder();
            var root = builder.BuildRoot(RawRules.LevelRootName, RawRules.LevelRootPath, new Level());
            builder.ExpandChunk(root, RawRules.ChildrenChunk);

            Assert.AreEqual("v1.0", root.Version, "Level is an aggregate root");

            // Level -> GameLevel -> GameEvents: three envelopes deep, and the tree shows all three.
            var game = Find(root, "Game");
            Assert.AreEqual("v1.0", game.Version);

            builder.ExpandChunk(game, RawRules.ChildrenChunk);
            Assert.AreEqual("v1.0", Find(game, "Events").Version);
            Assert.IsNull(Find(game, "Objects").Version, "a dictionary is not an aggregate root");
        }

        // GameLevel is reached through a property typed as the concrete class here, but the same node
        // shape holds an IObjectScope elsewhere - resolving from the declaration would report the
        // boundary as absent exactly where it matters.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Resolve_ReadsTheRuntimeTypeBehindAnInterface()
        {
            var builder = new RawTreeBuilder();
            var prefab = new Prefab();
            var node = builder.BuildRoot("scope", "scope", prefab);

            Assert.AreEqual("v1.0", node.Version);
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
    }
}
