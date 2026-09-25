using System.Collections.Generic;
using System.IO;
using System.Linq;
using BH.Services.Editor.Localization;
using NUnit.Framework;

namespace BH.Services.Shared.Tests
{
    // The public YAML is where UI text is edited and the table is what the game reads, so the two
    // drifting apart is either an edit nobody imported or a key a tool created that nobody exported -
    // and both look fine until a translator works from a file that is missing what the game shows.
    // A missing DocsPublic is a FAILURE, not an ignore: the submodule is part of the project, and a
    // checkout without it cannot say which copy is right.

    [TestFixture]
    public class StringsYamlParityTests
    {
        private const int ListedKeys = 20;

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void EveryLocaleTable_EqualsItsYamlFile()
        {
            Assert.IsTrue(Directory.Exists("DocsPublic"), "DocsPublic submodule is not checked out.");

            var collection = LocalizationTable.Find();
            Assert.IsNotNull(collection, "The string table collection did not resolve.");

            var problems = new List<string>();
            foreach (var table in collection.StringTables)
            {
                if (table == null) continue;

                var code = table.LocaleIdentifier.Code;
                var path = StringsSync.PathOf(code);
                if (!File.Exists(path))
                {
                    problems.Add($"{path} does not exist");
                    continue;
                }

                var inTable = StringsSync.ReadTable(collection, table);
                var inFile = StringsSync.ReadFile(path);

                var differing = inTable.Keys.Union(inFile.Keys)
                    .Where(k => !inTable.TryGetValue(k, out var a) || !inFile.TryGetValue(k, out var b) || a != b)
                    .OrderBy(k => k, System.StringComparer.Ordinal)
                    .ToList();

                if (differing.Count == 0) continue;
                problems.Add($"{path}: {differing.Count} key(s) differ from the table - " +
                             string.Join(", ", differing.Take(ListedKeys)) +
                             (differing.Count > ListedKeys ? ", ..." : string.Empty));
            }

            CollectionAssert.IsEmpty(problems,
                "The YAML and the table disagree. Edited the YAML? Run Tools/Localization/Import Strings. " +
                "A tool added keys to the table? Run Tools/Localization/Export Strings.");
        }
    }
}
