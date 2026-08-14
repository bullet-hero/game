using BH.GameEditor.Utils;
using BH.SDK.Models;
using BH.SDK.Models.Enums.Meta;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Values;
using NUnit.Framework;
using Version = System.Version;

namespace BH.GameEditor.Tests
{
    /// <summary>
    /// LevelSnapshotUtils: whole-aggregate replacement, and the deep-copy guarantee OpLevelFixRules
    /// relies on to keep a second Undo correct.
    /// </summary>
    public class LevelSnapshotUtilsTests
    {
        private static Level CreateLevel(int framerate, string objectName)
        {
            var level = new Level();
            level.Settings.Framerate = framerate;
            level.Game.Objects.Add(new ObjectId(1), new RectObject { ObjectId = new ObjectId(1), Name = objectName });
            return level;
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void TestApplyLevelReplacesEveryField()
        {
            var target = CreateLevel(60, "old");
            var source = CreateLevel(120, "new");

            LevelSnapshotUtils.Apply(target, source);

            Assert.AreEqual(120, target.Settings.Framerate);
            Assert.AreEqual("new", target.Game.Objects[new ObjectId(1)].Name);
            Assert.IsNotNull(target.Audio);
            Assert.IsNotNull(target.Resources);
        }

        // The invariant OpLevelFixRules depends on: the snapshot it holds must survive being applied
        // and then edited over. If Apply handed out the source's own object graph, this second Apply
        // would restore "mutated" instead of "new" - and in the editor that is a second Undo giving
        // back whatever the author typed after the first one.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void TestApplyLevelCopiesInsteadOfSharing()
        {
            var target = CreateLevel(60, "old");
            var source = CreateLevel(120, "new");

            LevelSnapshotUtils.Apply(target, source);
            target.Settings.Framerate = 30;
            target.Game.Objects[new ObjectId(1)].Name = "mutated";

            Assert.AreEqual(120, source.Settings.Framerate);
            Assert.AreEqual("new", source.Game.Objects[new ObjectId(1)].Name);

            LevelSnapshotUtils.Apply(target, source);

            Assert.AreEqual(120, target.Settings.Framerate);
            Assert.AreEqual("new", target.Game.Objects[new ObjectId(1)].Name);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void TestApplyMetaReplacesEveryField()
        {
            var target = new LevelMeta();
            var source = new LevelMeta
            {
                LevelName = new StringValue("name"),
                LevelDescription = new StringValue("description"),
                LevelVersion = new Version(3, 7),
                LevelAgeRating = AgeRating.Age16,
                LevelContentDescriptors = ContentDescriptor.Violence | ContentDescriptor.FlashingLights,
            };

            LevelSnapshotUtils.Apply(target, source);

            Assert.AreEqual(source.LevelId, target.LevelId);
            Assert.AreEqual(source.LevelName, target.LevelName);
            Assert.AreEqual(source.LevelDescription, target.LevelDescription);
            Assert.AreEqual(source.LevelLogo, target.LevelLogo);
            Assert.AreEqual(source.LevelVersion, target.LevelVersion);
            Assert.AreEqual(source.LevelLicense, target.LevelLicense);
            CollectionAssert.AreEqual(source.LevelAuthors, target.LevelAuthors);
            CollectionAssert.AreEqual(source.ResourcesMeta, target.ResourcesMeta);
            Assert.AreEqual(source.LevelAgeRating, target.LevelAgeRating);
            Assert.AreEqual(source.LevelContentDescriptors, target.LevelContentDescriptors);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void TestApplyMetaCopiesInsteadOfSharing()
        {
            var target = new LevelMeta();
            var source = new LevelMeta { LevelName = new StringValue("name") };

            LevelSnapshotUtils.Apply(target, source);
            target.LevelAuthors.Add(new BH.SDK.Models.Meta.Author());

            Assert.AreEqual(0, source.LevelAuthors.Count);
        }
    }
}
