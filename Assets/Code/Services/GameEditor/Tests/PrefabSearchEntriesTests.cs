using System.Collections.Generic;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.Services.GameEditor.Utils;
using BH.Services.Shared.Search.Models;
using NUnit.Framework;

namespace BH.Services.GameEditor.Tests
{
    /// <summary>
    /// The prefab picker's two tiers - the open level's own templates and this device's library.
    /// The merge lives outside PrefabSearchProvider precisely so it can be exercised here without a
    /// FileLoaderService and a folder of files behind it.
    /// </summary>
    public class PrefabSearchEntriesTests
    {
        private readonly List<SearchEntry> _output = new();

        [SetUp]
        public void SetUp() => _output.Clear();

        private static Prefab Make(PrefabId prefabId, string name, int objects = 0)
        {
            var prefab = new Prefab { PrefabId = prefabId };
            prefab.Root.Name = name;
            for (var i = 0; i < objects; i++)
            {
                var id = new ObjectId(i + 1);
                prefab.Objects.Add(id, new RectObject { ObjectId = id });
            }
            return prefab;
        }

        private static Dictionary<PrefabId, Prefab> Dict(params Prefab[] prefabs)
        {
            var dictionary = new Dictionary<PrefabId, Prefab>();
            foreach (var prefab in prefabs) dictionary.Add(prefab.PrefabId, prefab);
            return dictionary;
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Collect_TagsEachTierWithItsOwnOrigin()
        {
            var inLevel = PrefabId.NewGuid();
            var inLibrary = PrefabId.NewGuid();

            PrefabSearchEntries.Collect(Dict(Make(inLevel, "level")), Dict(Make(inLibrary, "library")), _output);

            Assert.AreEqual(2, _output.Count);
            Assert.AreEqual(SearchOrigin.Level, _output[0].Origin);
            Assert.AreEqual(SearchOrigin.Library, _output[1].Origin);
        }

        // Importing keeps the template's own id, so after an import the same PrefabId is in both
        // dictionaries - and a second row would be offering to import what is already there.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Collect_AnIdInBothTiers_AppearsOnceAsTheLevelsOwn()
        {
            var shared = PrefabId.NewGuid();

            PrefabSearchEntries.Collect(Dict(Make(shared, "edited here")), Dict(Make(shared, "as exported")), _output);

            Assert.AreEqual(1, _output.Count);
            Assert.AreEqual(SearchOrigin.Level, _output[0].Origin);
            Assert.AreEqual("edited here", _output[0].Title);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Collect_NumbersBothTiersWithOneRunningCounter()
        {
            var level = Dict(Make(PrefabId.NewGuid(), "a"), Make(PrefabId.NewGuid(), "b"));
            var library = Dict(Make(PrefabId.NewGuid(), "c"));

            PrefabSearchEntries.Collect(level, library, _output);

            Assert.AreEqual(3, _output.Count);
            Assert.AreEqual(0, _output[0].Order);
            Assert.AreEqual(1, _output[1].Order);
            Assert.AreEqual(2, _output[2].Order);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Collect_AnUnnamedTemplateStillReadsAsSomething()
        {
            PrefabSearchEntries.Collect(Dict(Make(PrefabId.NewGuid(), string.Empty, objects: 3)), null, _output);

            Assert.AreEqual(PrefabSearchEntries.Unnamed, _output[0].Title);
            // Four, not three: the count includes the template root, which is a FIELD on
            // Prefab and never an entry in Objects.
            Assert.AreEqual("4 objects", _output[0].Subtitle);
        }

        // A level that is not open and a library that was never read are both ordinary states, and
        // neither may be the thing that throws inside a search index rebuild.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Collect_NeitherTier_CollectsNothing()
        {
            PrefabSearchEntries.Collect(null, null, _output);

            Assert.AreEqual(0, _output.Count);
        }
    }
}
