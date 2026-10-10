using System.Collections.Generic;
using BH.Services.Editor;
using BH.Services.Editor.Localization;
using BH.Shared.Utils;
using NUnit.Framework;

namespace BH.Services.Shared.Tests
{
    // Needs the TABLE: calls the Editor tools (Audit Keys, Validate Hint Keys) and never rescans. Orphan
    // entries are deliberately not asserted (Audit Orphan Entries). Docs/TESTING-LOCKS.md

    [TestFixture]
    public class LocalizationTableTests
    {
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void EveryKeyDeclaredInCode_HasAnEntry()
        {
            var collection = LocalizationTable.Find();
            Assert.IsNotNull(collection, "The string table collection did not resolve.");

            var present = LocalizationTable.Keys(collection);
            var missing = new List<string>();

            foreach (var pair in LocalizationKeyAudit.CollectDeclaredKeys())
            {
                // A malformed key is the other test's finding, and reporting it here as well would
                // say the same defect twice while naming the wrong fix: the key has to change, and
                // an entry must NOT be created for it.
                if (!LocalizationKeyFormat.IsValid(pair.Key, out _)) continue;
                if (present.Contains(pair.Key)) continue;

                missing.Add($"{pair.Key} ({pair.Value})");
            }

            missing.Sort(System.StringComparer.Ordinal);
            CollectionAssert.IsEmpty(missing,
                "Keys declared in code with no entry in the table. " +
                "Run Tools/Localization/Create Missing Entries.");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void EveryHintKeyInMarkup_IsValidAndOfOneKind()
        {
            var problems = HintKeyValidator.CollectProblems(out var summary);

            CollectionAssert.IsEmpty(problems,
                $"Hint keys authored in UXML are wrong ({summary}). " +
                "Run Tools/Localization/Validate Hint Keys.");
        }
    }
}
