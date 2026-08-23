using System.Collections.Generic;
using System.Reflection;
using BH.Core.Services;
using BH.Services.Shared.Build;
using NUnit.Framework;
using UnityEngine;

namespace BH.Services.Shared.Tests
{
    // The service reads BuildSpecifications in its injected constructor, and a scripting symbol
    // cannot be varied inside a test run - so every case here goes through the constructor that
    // takes the pair. That is the reason that overload exists: without it exactly one pairing (the
    // one the Editor compiles as) would be reachable, and it is the pairing least likely to be
    // misconfigured.

    /// <summary> What the build's spec asset hands to the rest of the game. </summary>
    public class BuildSpecServiceTests
    {
        private readonly List<Object> _created = new();

        [TearDown]
        public void TearDown()
        {
            foreach (var asset in _created)
                if (asset != null)
                    Object.DestroyImmediate(asset);
            _created.Clear();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Matches_IsBothHalvesOfThePair()
        {
            var spec = Spec(GamePlatform.Windows, GameDistributionChannel.Steam);

            Assert.IsTrue(spec.Matches(GamePlatform.Windows, GameDistributionChannel.Steam));
            Assert.IsFalse(spec.Matches(GamePlatform.Linux, GameDistributionChannel.Steam));
            Assert.IsFalse(spec.Matches(GamePlatform.Windows, GameDistributionChannel.Independent));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void KeepsTheAuthoredLinkOrder()
        {
            var discord = Link("discord", "https://discord.gg/x");
            var youtube = Link("youtube", "https://youtube.com/x");
            var spec = Spec(GamePlatform.Windows, GameDistributionChannel.Steam, discord, youtube);

            var service = Service(spec, GamePlatform.Windows, GameDistributionChannel.Steam);

            Assert.AreEqual(2, service.CommunityLinks.Count);
            Assert.AreSame(discord, service.CommunityLinks[0]);
            Assert.AreSame(youtube, service.CommunityLinks[1]);
        }

        // A deleted link asset leaves a null hole in the array rather than shortening it, and the
        // view walks that list without null checks of its own.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void DropsNullLinks()
        {
            var discord = Link("discord", "https://discord.gg/x");
            var spec = Spec(GamePlatform.Windows, GameDistributionChannel.Steam, null, discord, null);

            var service = Service(spec, GamePlatform.Windows, GameDistributionChannel.Steam);

            Assert.AreEqual(1, service.CommunityLinks.Count);
            Assert.AreSame(discord, service.CommunityLinks[0]);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void WithoutASpec_ReportsEmptyRatherThanThrowing()
        {
            var service = Service(null, GamePlatform.Android, GameDistributionChannel.RuStore);

            Assert.IsNull(service.Spec);
            Assert.IsNotNull(service.CommunityLinks);
            Assert.AreEqual(0, service.CommunityLinks.Count);
            Assert.AreEqual(GamePlatform.Android, service.Platform);
            Assert.AreEqual(GameDistributionChannel.RuStore, service.Channel);
            Assert.IsFalse(service.TryGetText("editor-settings_community_discord-title", out _));
            Assert.IsNull(service.GetAsset<Texture2D>("store-badge"));
        }

        // The spec a build carries and the pair a build IS are separate facts, and the service keeps
        // them separate on purpose: collapsing them would hide a mis-assembled build behind a value
        // that looks deliberate.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AMismatchedSpecIsStillUsed_AndStillReportsTheRealPair()
        {
            var spec = Spec(GamePlatform.Windows, GameDistributionChannel.Steam);

            var service = Service(spec, GamePlatform.Android, GameDistributionChannel.GooglePlay);

            Assert.AreSame(spec, service.Spec);
            Assert.AreEqual(GamePlatform.Android, service.Platform);
            Assert.AreEqual(GameDistributionChannel.GooglePlay, service.Channel);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void TextOverride_ResolvesInTheActiveLanguage()
        {
            var spec = Spec(GamePlatform.Windows, GameDistributionChannel.Steam);
            SetField(spec, "_texts", new[]
            {
                Text("menu_start_play", ("en", "Play"), ("ru", "Играть")),
            });

            var localization = new LocalizationService();
            localization.SetLanguage("ru");
            var service = new BuildSpecService(spec, localization,
                GamePlatform.Windows, GameDistributionChannel.Steam);

            Assert.IsTrue(service.TryGetText("menu_start_play", out var text));
            Assert.AreEqual("Играть", text);
        }

        // A build-specific line exists because the build needs it said; an untranslated one is worth
        // showing in the language it was written in rather than falling through to a table that has
        // no entry for the key at all.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void TextOverride_FallsBackToTheFirstLanguageWritten()
        {
            var spec = Spec(GamePlatform.Windows, GameDistributionChannel.Steam);
            SetField(spec, "_texts", new[] { Text("menu_start_play", ("en", "Play")) });

            var localization = new LocalizationService();
            localization.SetLanguage("ru");
            var service = new BuildSpecService(spec, localization,
                GamePlatform.Windows, GameDistributionChannel.Steam);

            Assert.IsTrue(service.TryGetText("menu_start_play", out var text));
            Assert.AreEqual("Play", text);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void TextOverride_SaysNothingAboutAKeyItDoesNotName()
        {
            var spec = Spec(GamePlatform.Windows, GameDistributionChannel.Steam);
            SetField(spec, "_texts", new[] { Text("menu_start_play", ("en", "Play")) });

            var service = Service(spec, GamePlatform.Windows, GameDistributionChannel.Steam);

            Assert.IsFalse(service.TryGetText("menu_start_quit", out _));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void GetAsset_FindsByIdAndTypeChecks()
        {
            var texture = new Texture2D(1, 1);
            _created.Add(texture);

            var spec = Spec(GamePlatform.Windows, GameDistributionChannel.Steam);
            SetField(spec, "_assets", new[] { AssetEntry("store-badge", texture) });

            var service = Service(spec, GamePlatform.Windows, GameDistributionChannel.Steam);

            Assert.AreSame(texture, service.GetAsset<Texture2D>("store-badge"));
            Assert.IsNull(service.GetAsset<Texture2D>("missing-id"));
        }

        private BuildSpecService Service(BuildSpec spec, GamePlatform platform, GameDistributionChannel channel)
            => new(spec, new LocalizationService(), platform, channel);

        private BuildSpec Spec(GamePlatform platform, GameDistributionChannel channel,
            params CommunityLinkAsset[] links)
        {
            var spec = Create<BuildSpec>();
            SetField(spec, "_platform", platform);
            SetField(spec, "_channel", channel);
            SetField(spec, "_communityLinks", links);
            return spec;
        }

        private CommunityLinkAsset Link(string id, string url)
        {
            var link = Create<CommunityLinkAsset>();
            SetField(link, "_id", id);
            SetField(link, "_url", url);
            return link;
        }

        private static BuildSpecText Text(string key, params (string language, string text)[] values)
        {
            var entry = new BuildSpecText();
            SetField(entry, "_key", key);

            var written = new BuildSpecLanguageText[values.Length];
            for (var i = 0; i < values.Length; i++)
            {
                written[i] = new BuildSpecLanguageText();
                SetField(written[i], "_languageCode", values[i].language);
                SetField(written[i], "_text", values[i].text);
            }

            SetField(entry, "_values", written);
            return entry;
        }

        private static BuildSpecAssetEntry AssetEntry(string id, Object asset)
        {
            var entry = new BuildSpecAssetEntry();
            SetField(entry, "_id", id);
            SetField(entry, "_asset", asset);
            return entry;
        }

        private T Create<T>() where T : ScriptableObject
        {
            var asset = ScriptableObject.CreateInstance<T>();
            _created.Add(asset);
            return asset;
        }

        private static void SetField(object target, string field, object value)
            => target.GetType()
                .GetField(field, BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(target, value);
    }
}
