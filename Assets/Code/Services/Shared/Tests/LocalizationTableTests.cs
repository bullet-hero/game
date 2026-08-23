using System.Collections.Generic;
using BH.Services.Editor;
using BH.Services.Editor.Localization;
using BH.Shared.Utils;
using NUnit.Framework;

namespace BH.Services.Shared.Tests
{
    // The half of the localization contract that needs the TABLE, and therefore could not be
    // asserted until this assembly was given the two Unity.Localization references (through the
    // AssemblyBuilder assets, per the project's convention - not by hand-editing the asmdef).
    //
    // `LocalizationCoverageTests` is the other half and deliberately reads FILES ONLY: markup with
    // no binding, and key literals that break the grammar. Between them the four failures that used
    // to reach a player rather than a build are all covered:
    //
    //   text authored and never bound        -> LocalizationCoverageTests
    //   a key literal that breaks the rules  -> LocalizationCoverageTests
    //   a key declared in code with no entry -> here
    //   a hint key that is wrong or two-kinded -> here
    //
    // THESE CALL THE EDITOR TOOLS RATHER THAN RESCANNING. `Audit Keys` and `Validate Hint Keys` own
    // the rules about which literals count as keys, which paths are skipped and which keys are
    // DERIVED at runtime rather than written; a second copy of that here would be the same drift the
    // tools exist to prevent, and would pass while the tool that the author actually runs failed.
    //
    // What is NOT asserted, on purpose: orphan entries (an entry can legitimately be used from
    // somewhere no scanner looks) and retired term spellings (a wording call, not a defect). Both
    // stay reports - see `Audit Orphan Entries` and `Audit Terms`.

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
