using System.Collections.Generic;
using BH.GameEditor.Raw;
using BH.SDK.Models;
using NUnit.Framework;
using BH.Services.GameEditor.Agent;

namespace BH.Services.GameEditor.Tests
{
    public class AgentRawPathsTests
    {
        private const string TwoRects =
            "[{\"op\":\"create\",\"type\":\"rect\",\"ref\":\"$a\",\"start\":10,\"name\":\"ring\"}," +
            "{\"op\":\"create\",\"type\":\"rect\",\"ref\":\"$b\",\"start\":20}]";

        [TestCase("level", "Level")]
        [TestCase("meta", "LevelMeta")]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void ARootPath_ResolvesToItsRoot(string path, string name)
        {
            var resolved = AgentRawPaths.TryResolve(new RawTreeBuilder(), new Level(), new LevelMeta(), path,
                out var node, out _);

            Assert.IsTrue(resolved);
            Assert.AreEqual(name, node.Name);
            Assert.AreEqual(RawSlot.Root, node.Slot);
        }

        [TestCase("")]
        [TestCase("levels")]
        [TestCase("other.x")]
        [TestCase("level.no_such_key")]
        [TestCase("level[")]
        [TestCase("level#")]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void ABadPath_FailsWithAMessage(string path)
        {
            var resolved = AgentRawPaths.TryResolve(new RawTreeBuilder(), new Level(), new LevelMeta(), path,
                out var node, out var error);

            Assert.IsFalse(resolved);
            Assert.IsNull(node?.Parent);
            Assert.IsNotEmpty(error);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void EveryNodeOfARealLevel_ResolvesBackFromItsOwnPath()
        {
            using var bed = new AgentTestBed(true);
            Assert.IsTrue(bed.Run(TwoRects));
            bed.Meta.LevelTags.Add("bullets");

            var builder = new RawTreeBuilder();
            var visited = 0;
            var sawDictionaryItem = false;
            var sawListItem = false;
            var queue = new Queue<RawNode>();
            queue.Enqueue(builder.BuildRoot("Level", "level", bed.Level));
            queue.Enqueue(builder.BuildRoot("LevelMeta", "meta", bed.Meta));

            while (queue.Count > 0 && visited < 4000)
            {
                var node = queue.Dequeue();
                visited++;
                sawDictionaryItem |= node.Slot == RawSlot.DictItem;
                sawListItem |= node.Slot == RawSlot.ListItem;

                var found = AgentRawPaths.TryResolve(new RawTreeBuilder(), bed.Level, bed.Meta, node.Path,
                    out var resolved, out var error);
                Assert.IsTrue(found, $"{node.Path}: {error}");
                Assert.AreEqual(node.Path, resolved.Path);
                Assert.AreEqual(node.Kind, resolved.Kind);

                if (!node.IsExpandable || node.Depth >= 6) continue;
                builder.ExpandChunk(node, 20);
                foreach (var child in node.Children) queue.Enqueue(child);
            }

            Assert.Greater(visited, 100);
            Assert.IsTrue(sawDictionaryItem, "the walk reached no dictionary item");
            Assert.IsTrue(sawListItem, "the walk reached no list item");
        }
    }
}
