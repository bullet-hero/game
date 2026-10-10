using System;
using System.Linq;
using System.Reflection;
using BH.GameEditor.Utils;
using BH.SDK.Models;
using BH.SDK.Models.Audio;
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
            level.Settings.Fps = framerate;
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

            Assert.AreEqual(120, target.Settings.Fps);
            Assert.AreEqual("new", target.Game.Objects[new ObjectId(1)].Name);
            Assert.IsNotNull(target.Audio);
            Assert.IsNotNull(target.Resources);
        }

        // The snapshot must survive being applied and edited over, or a second Undo restores what was typed
        // since.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void TestApplyLevelCopiesInsteadOfSharing()
        {
            var target = CreateLevel(60, "old");
            var source = CreateLevel(120, "new");

            LevelSnapshotUtils.Apply(target, source);
            target.Settings.Fps = 30;
            target.Game.Objects[new ObjectId(1)].Name = "mutated";

            Assert.AreEqual(120, source.Settings.Fps);
            Assert.AreEqual("new", source.Game.Objects[new ObjectId(1)].Name);

            LevelSnapshotUtils.Apply(target, source);

            Assert.AreEqual(120, target.Settings.Fps);
            Assert.AreEqual("new", target.Game.Objects[new ObjectId(1)].Name);
        }

        // Catches a forgotten aggregate: Apply is a hand-written field list, so a new Level aggregate nobody
        // adds is silently not restored. The count assertion makes a new one fail HERE.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void TestApplyLevelCarriesEveryAggregate()
        {
            var aggregates = typeof(Level)
                .GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .Where(property => property.CanRead && property.CanWrite)
                .ToList();

            Assert.AreEqual(5, aggregates.Count,
                "Level's aggregate count moved. Seed the new one in Populate below and add it to " +
                "LevelSnapshotUtils.Apply, or an editor Undo silently stops restoring it: " +
                string.Join(", ", aggregates.Select(property => property.Name)));

            var source = Populate();
            var target = new Level();

            LevelSnapshotUtils.Apply(target, source);

            // The generated Level.Equals walks the whole graph, so one comparison covers all five.
            Assert.AreEqual(source, target);

            foreach (var property in aggregates)
            {
                Assert.AreNotSame(property.GetValue(source), property.GetValue(target),
                    $"Level.{property.Name} was handed the source's own instance instead of a copy");
            }
        }

        /// <summary> A level whose every aggregate differs from a fresh one - without that, an
        /// aggregate Apply forgets is indistinguishable from one it copied. </summary>
        private static Level Populate()
        {
            var level = CreateLevel(120, "populated");

            level.Audio.Tracks.Add(new AudioId(1), new LevelTrack());
            level.Resources.Prefabs.Add(new PrefabId(Guid.NewGuid()), new Prefab());
            level.Hints.Limits.Instances = 42;

            return level;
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