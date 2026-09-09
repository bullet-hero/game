using System.Collections.Generic;
using System.Linq;
using BH.Core.Models.Scriptables;
using NUnit.Framework;
using UnityEditor;

namespace BH.Core.Tests
{
    // WHAT THESE LOCK IS A NUMBER, not an asset. A positive AudioResourceId or FontResourceId is
    // written into level files and resolved against THIS build, so the id and the asset behind it
    // have to stay married for the life of the format - see GamePresetCatalog's own header, and the
    // SDK's Docs/IDENTIFIERS.md under "Stability" for why this class of id is the only one that can
    // drift at all.
    //
    // FOUR WAYS IT CAN BREAK, and each is a separate test because they fail for different reasons:
    // the id moves (a renumbering), the asset stops being listed in GameResources (it ships but
    // nothing registers it, or the reverse), the reference inside it goes null (a deleted clip), or
    // the licence ranges stop covering it (a preset added without extending the range that credits
    // its pack). The first is what actually happened to the shape library; the last is an
    // attribution error rather than a gameplay one, which is why it is asserted just as hard.
    //
    // The assets are found by TYPE rather than by folder, so moving Assets/Settings/Audio/Presets/
    // somewhere else does not quietly empty the suite - a folder path that matches nothing looks
    // exactly like a family with no presets.

    /// <summary> The game-defined audio and font presets still say what the frozen catalogue says. </summary>
    [TestFixture]
    public class GamePresetCatalogTests
    {
        private const string GameResourcesPath = "Assets/Settings/Root/GameResources.asset";

        private GameResources _resources;
        private AudioResourceScriptable[] _audioAssets;
        private FontResourceScriptable[] _fontAssets;

        [SetUp]
        public void SetUp()
        {
            _resources = AssetDatabase.LoadAssetAtPath<GameResources>(GameResourcesPath);
            Assert.That(_resources, Is.Not.Null, $"No game resources at {GameResourcesPath}");

            _audioAssets = LoadAll<AudioResourceScriptable>();
            _fontAssets = LoadAll<FontResourceScriptable>();
        }

        private static T[] LoadAll<T>() where T : UnityEngine.Object
        {
            return AssetDatabase.FindAssets($"t:{typeof(T).Name}")
                .Select(AssetDatabase.GUIDToAssetPath)
                .Select(AssetDatabase.LoadAssetAtPath<T>)
                .Where(asset => asset != null)
                .ToArray();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AudioPresets_MatchCatalog()
        {
            var expected = GamePresetCatalog.Audio.ToDictionary(row => row.Id);
            var actual = _audioAssets.ToDictionary(asset => asset.AudioResourceId.value);

            CollectionAssert.AreEquivalent(expected.Keys, actual.Keys,
                "the set of game-defined audio ids moved");

            foreach (var (id, row) in expected)
            {
                var asset = actual[id];
                Assert.That(asset.name, Is.EqualTo(row.Asset), $"audio {id}: preset asset renamed");
                Assert.That(asset.Clip, Is.Not.Null, $"audio {id} ({row.Asset}): clip reference is null");
                Assert.That(asset.Clip.name, Is.EqualTo(row.Target), $"audio {id}: points at another clip");
                Assert.That(asset.Group, Is.Not.Null, $"audio {id} ({row.Asset}): group reference is null");
                Assert.That(asset.Group.name, Is.EqualTo(row.Group), $"audio {id}: moved to another pack");
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void FontPresets_MatchCatalog()
        {
            var expected = GamePresetCatalog.Fonts.ToDictionary(row => row.Id);
            var actual = _fontAssets.ToDictionary(asset => asset.FontResourceId.value);

            CollectionAssert.AreEquivalent(expected.Keys, actual.Keys,
                "the set of game-defined font ids moved");

            foreach (var (id, row) in expected)
            {
                var asset = actual[id];
                Assert.That(asset.name, Is.EqualTo(row.Asset), $"font {id}: preset asset renamed");
                Assert.That(asset.Font, Is.Not.Null, $"font {id} ({row.Asset}): font reference is null");
                Assert.That(asset.Font.name, Is.EqualTo(row.Target), $"font {id}: points at another font");
            }
        }

        // Uniqueness is asserted on the ASSETS rather than on the catalogue, because two assets
        // claiming one id is the failure mode a hand-maintained table has and a generator did not:
        // the ToDictionary above would throw on it with a message about a duplicate key, which says
        // nothing about which two assets collided.

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AudioPresetIds_AreUniqueAndGameDefined()
        {
            AssertUniqueAndGameDefined(_audioAssets.Select(a => (a.name, a.AudioResourceId.value)), "audio");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void FontPresetIds_AreUniqueAndGameDefined()
        {
            AssertUniqueAndGameDefined(_fontAssets.Select(a => (a.name, a.FontResourceId.value)), "font");
        }

        private static void AssertUniqueAndGameDefined(IEnumerable<(string Name, int Id)> presets, string family)
        {
            var seen = new Dictionary<int, string>();
            foreach (var (name, id) in presets)
            {
                Assert.That(id, Is.GreaterThan(0), $"{family} preset {name} is not game-defined");
                Assert.That(seen.ContainsKey(id), Is.False,
                    $"{family} id {id} is claimed by both {name} and {(seen.TryGetValue(id, out var other) ? other : null)}");
                seen[id] = name;
            }
        }

        // The asset name carries the id because that is the only place it is visible in the Project
        // window - a preset whose name and id disagree is the one an author corrects the wrong half of.

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void PresetAssetNames_StartWithTheirId()
        {
            foreach (var asset in _audioAssets)
                Assert.That(asset.name, Does.StartWith($"{asset.AudioResourceId.value}_"), "audio preset");
            foreach (var asset in _fontAssets)
                Assert.That(asset.name, Does.StartWith($"{asset.FontResourceId.value}_"), "font preset");
        }

        // GameResources is what the game actually reads, so an asset on disk that is not in its list
        // ships as dead weight and an id in the list twice registers twice. Neither is visible from
        // the assets themselves.

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void GameResources_ListsEveryAudioPresetExactlyOnce()
        {
            AssertListedOnce(_resources.AudioPresets, _audioAssets, "audio");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void GameResources_ListsEveryFontPresetExactlyOnce()
        {
            AssertListedOnce(_resources.FontPresets, _fontAssets, "font");
        }

        private static void AssertListedOnce<T>(IReadOnlyList<T> listed, IReadOnlyList<T> onDisk, string family)
            where T : UnityEngine.Object
        {
            Assert.That(listed, Has.No.Null, $"GameResources has an empty {family} preset slot");
            CollectionAssert.AreEquivalent(onDisk, listed,
                $"GameResources' {family} presets differ from the {family} preset assets on disk");
            Assert.That(listed.Distinct().Count(), Is.EqualTo(listed.Count),
                $"GameResources lists a {family} preset more than once");
        }

        // A licence covers id RANGES, so adding a preset past the end of a pack's range leaves it
        // credited to nobody - and a range widened over another pack's ids credits it to the wrong
        // author. Both are silent, and both are attribution claims the game publishes.

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void EveryAudioId_IsCoveredByExactlyOneLicense()
        {
            AssertCoveredOnce(_audioAssets.Select(a => (a.name, a.AudioResourceId.value)), _resources.AudioMetas, "audio");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void EveryFontId_IsCoveredByExactlyOneLicense()
        {
            AssertCoveredOnce(_fontAssets.Select(a => (a.name, a.FontResourceId.value)), _resources.FontMetas, "font");
        }

        private static void AssertCoveredOnce(IEnumerable<(string Name, int Id)> presets,
            IReadOnlyList<GameResourceMetaScriptable> metas, string family)
        {
            Assert.That(metas, Is.Not.Empty, $"no {family} licence assets are listed at all");
            Assert.That(metas, Has.No.Null, $"GameResources has an empty {family} licence slot");

            foreach (var (name, id) in presets)
            {
                var covering = metas.Where(meta => meta.Covers(id)).ToArray();
                Assert.That(covering.Length, Is.EqualTo(1),
                    $"{family} {id} ({name}) is covered by {covering.Length} licences: " +
                    $"{string.Join(", ", covering.Select(meta => meta.Title))}");
            }
        }
    }
}
