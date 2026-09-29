using System;
using System.Collections.Generic;
using BH.Core.Services;
using BH.Core.Utils;
using BH.SDK.Models;
using BH.SDK.Models.Enums.Resources;
using BH.SDK.Models.Meta;
using BH.SDK.Models.Values;
using BH.Shared.Localization;
using NUnit.Framework;
using UniRx;
using MetaAuthor = BH.SDK.Models.Meta.Author;

namespace BH.Core.Tests
{
    // Two decisions live here and both fail quietly on somebody else's data. WHICH record gets the
    // line: a level whose sfx are resources too must not have one of them announced as its music,
    // and a level authored before the flag existed must still credit its musician - which is what
    // the single-audio fallback is for, not convenience. And WHAT the line says: a record can carry
    // a title without authors, authors without a title, or neither, and the last one has to produce
    // an empty string rather than a dangling "Music: ".
    public class ResourceCreditUtilsTests
    {
        private sealed class Text : ILocalizedText
        {
            private readonly Dictionary<string, string> _entries = new(StringComparer.Ordinal)
            {
                [ResourceCreditUtils.MusicRoleKey] = "Music",
            };

            public IObservable<Unit> LanguageChanged => new Subject<Unit>();
            public IReadOnlyList<string> AvailableLanguages { get; } = new List<string> { "en" };
            public string CurrentLanguage => "en";

            public bool TryGet(string key, out string text) => _entries.TryGetValue(key, out text);

            public bool TryGetTemplate(string key, string languageCode, out string text)
                => TryGet(key, out text);

            public string Get(string key) => TryGet(key, out var text) ? text : key;
            public string GetOr(string key, string fallback) => TryGet(key, out var text) ? text : fallback;
            public string Get(string key, params object[] args) => string.Format(Get(key), args);
            public IReadOnlyList<string> KeysWithPrefix(string prefix) => new List<string>();
        }

        private static ResourceMeta Record(ResourceType type, bool featured = false,
            string title = null, params string[] authors)
        {
            var record = new ResourceMeta
            {
                ResourceType = type,
                ResourceFeatured = featured,
            };

            if (title != null) record.ResourceTitle = new StringValue(title);

            foreach (var author in authors)
                record.ResourceAuthors.Add(new MetaAuthor(new StringValue(author), string.Empty));

            return record;
        }

        private static LevelMeta Meta(params ResourceMeta[] records)
        {
            var meta = new LevelMeta();
            foreach (var record in records) meta.ResourcesMeta.Add(record);
            return meta;
        }

        // ==================== Which record ====================

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void AFeaturedRecord_WinsOverAnUnfeaturedOneDeclaredEarlier()
        {
            var plain = Record(ResourceType.Audio, title: "sfx");
            var featured = Record(ResourceType.Audio, featured: true, title: "the music");

            Assert.IsTrue(ResourceCreditUtils.TryGetFeaturedMusic(Meta(plain, featured), out var record));
            Assert.AreSame(featured, record);
        }

        // The fallback, and the reason every level authored before the flag existed still credits
        // its musician.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void OneAudioRecordAndNothingFeatured_IsTheMusic()
        {
            var only = Record(ResourceType.Audio, title: "the music");

            Assert.IsTrue(ResourceCreditUtils.TryGetFeaturedMusic(Meta(only), out var record));
            Assert.AreSame(only, record);
        }

        // Two of them and nothing ticked: the level has sfx as resources too, and guessing which is
        // the music is exactly what the flag exists to stop.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TwoAudioRecordsAndNothingFeatured_IsNoMusic()
        {
            var meta = Meta(Record(ResourceType.Audio, title: "a"), Record(ResourceType.Audio, title: "b"));

            Assert.IsFalse(ResourceCreditUtils.TryGetFeaturedMusic(meta, out var record));
            Assert.IsNull(record);
        }

        // The flag is generic on purpose - cover art may carry it one day - so the TYPE is what
        // keeps a featured texture out of the music line.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void AFeaturedTexture_IsNeverTheMusic()
        {
            var meta = Meta(Record(ResourceType.Texture, featured: true, title: "cover"));

            Assert.IsFalse(ResourceCreditUtils.TryGetFeaturedMusic(meta, out _));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void NoResourcesAtAll_IsNoMusic()
        {
            Assert.IsFalse(ResourceCreditUtils.TryGetFeaturedMusic(Meta(), out _));
            Assert.IsFalse(ResourceCreditUtils.TryGetFeaturedMusic(null, out _));
        }

        // ==================== What the line says ====================

        private static string Line(ResourceMeta record)
            => ResourceCreditUtils.BuildMusicLine(record, new LocalizationService(), new Text());

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TitleAndAuthors_ReadAsBoth()
        {
            var line = Line(Record(ResourceType.Audio, true, "Nocturne", "vertoker", "someone"));

            Assert.AreEqual("Music: Nocturne - vertoker, someone", line);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void AuthorsAlone_ReadWithoutASeparator()
        {
            Assert.AreEqual("Music: vertoker", Line(Record(ResourceType.Audio, true, null, "vertoker")));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TitleAlone_ReadsWithoutASeparator()
        {
            Assert.AreEqual("Music: Nocturne", Line(Record(ResourceType.Audio, true, "Nocturne")));
        }

        // Empty is the ANSWER, not a placeholder: the card hides the row rather than writing
        // "Music: unknown".
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void NeitherTitleNorAuthors_IsAnEmptyLine()
        {
            Assert.IsEmpty(Line(Record(ResourceType.Audio, true)));
            Assert.IsEmpty(Line(null));
        }

        // A record somebody started and left: a blank name is skipped rather than written as an
        // empty slot, exactly as the level's own authors line does it.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ABlankAuthorName_IsSkipped()
        {
            var line = Line(Record(ResourceType.Audio, true, "Nocturne", "  ", "vertoker"));

            Assert.AreEqual("Music: Nocturne - vertoker", line);
        }
    }
}
