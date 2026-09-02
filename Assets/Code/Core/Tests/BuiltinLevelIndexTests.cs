using System.Text.RegularExpressions;
using BH.Core.Models.Levels;
using BH.SDK.Serialization.Serializers;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace BH.Core.Tests
{
    // index.json is the only way a builtin level is discoverable at all on Android, so what it can
    // survive matters more than what it can express: a row this build does not fully understand must
    // cost that row and nothing else.
    public class BuiltinLevelIndexTests
    {
        private const string Json = @"{""levels"":[
            {""slug"":""volcano"",""meta"":""json"",""level"":""blob""},
            {""slug"":""tutorial""}
        ]}";

        private static BuiltinLevelIndex Parse() => BuiltinLevelIndex.Parse(Json);

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Parse_ReadsSlugAndBothFormats()
        {
            var index = Parse();

            Assert.AreEqual(2, index.Levels.Count);
            Assert.AreEqual("volcano", index.Levels[0].Slug);
            Assert.AreEqual(SerializationType.Json, index.Levels[0].ResolveMetaFormat());
            Assert.AreEqual(SerializationType.Blob, index.Levels[0].ResolveLevelFormat());
        }

        // Both formats default to json, so an entry may state only its slug.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Parse_EntryWithoutFormats_IsJson()
        {
            var index = Parse();

            Assert.AreEqual(SerializationType.Json, index.Levels[1].ResolveMetaFormat());
            Assert.AreEqual(SerializationType.Json, index.Levels[1].ResolveLevelFormat());
        }

        [TestCase("", false)]
        [TestCase("   ", false)]
        [TestCase(null, false)]
        [TestCase("volcano", true)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void IsValid_NeedsASlug(string slug, bool expected)
        {
            Assert.AreEqual(expected, new BuiltinLevelEntry { Slug = slug }.IsValid());
        }

        // A catalogue that is not one at all costs the builtin levels and nothing else - the game
        // still boots and still lists the player's own work.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Parse_NotJson_ReturnsNull()
        {
            // Expect rather than ignoreFailingMessages: that flag is global and stays on, so it
            // silences whatever test runs next.
            LogAssert.Expect(LogType.Error, new Regex("Can't read the builtin level index"));
            Assert.IsNull(BuiltinLevelIndex.Parse("{ this is not json"));
        }

        [TestCase("")]
        [TestCase(null)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Parse_Empty_ReturnsNull(string json)
        {
            Assert.IsNull(BuiltinLevelIndex.Parse(json));
        }

        // A word nothing recognises degrades to json rather than refusing the row - the same stance
        // every other unknown value in this project takes.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ResolveFormat_UnknownWord_IsJson()
        {
            var entry = new BuiltinLevelEntry { Slug = "x", MetaFormat = "yaml", LevelFormat = "BLOB" };

            Assert.AreEqual(SerializationType.Json, entry.ResolveMetaFormat());
            Assert.AreEqual(SerializationType.Blob, entry.ResolveLevelFormat(), "case is not identity");
        }
    }
}
