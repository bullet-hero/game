using BH.SDK.Interop;
using BH.Services.GameEditor.Utils;
using NUnit.Framework;

namespace BH.Services.GameEditor.Tests
{
    // Pins the derivation, not the wording: code to readable text, count and path only when meaningful, full
    // copy.
    public class InteropTextServiceTests
    {
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void IssueLabel_HumanizesTheCode()
        {
            var issue = new InteropIssue(InteropSeverity.Dropped, "theme_key_unreadable", "…", "events");
            Assert.AreEqual("Theme Key Unreadable", InteropTextService.IssueLabel(issue));
        }

        // One occurrence needs no count, and the places are what an author acts on - a count alone
        // answers "how bad" and never "where".
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void IssuePaths_NamesEveryPlaceAndCountsThemWhenThereIsMoreThanOne()
        {
            var once = new InteropIssue(InteropSeverity.Dropped, "triggers", "…", "objects[17]");
            Assert.AreEqual("at objects[17]", InteropTextService.IssuePaths(once));

            var report = new InteropReport();
            report.Dropped("triggers", "…", "objects[17]");
            report.Dropped("triggers", "…", "objects[42]");
            var twice = report.Issues[0];

            Assert.AreEqual("2 times, at objects[17], objects[42]", InteropTextService.IssuePaths(twice));
        }

        // A finding with nowhere to look still counts, and must not invent a place.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void IssuePaths_WithNoPlaceAtAll_IsEmpty()
        {
            var issue = new InteropIssue(InteropSeverity.Dropped, "triggers", "…", null);
            Assert.IsEmpty(InteropTextService.IssuePaths(issue));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Summary_SaysHowManyAndHowBad()
        {
            var report = new InteropReport();
            report.Approximated("ease_bounce", "…");
            report.Dropped("triggers", "…");

            var summary = InteropTextService.Summary(report, "Level import");

            StringAssert.Contains("2", summary);
            StringAssert.Contains(InteropTextService.SeverityLabel(InteropSeverity.Dropped), summary);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Summary_OfACleanReport_SaysNothingWasLost()
        {
            StringAssert.Contains("nothing", InteropTextService.Summary(new InteropReport(), "Export"));
        }

        // What an author pastes into a bug report has to carry the codes: those are what a test
        // asserts on and what a search finds, unlike the sentence above them.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ToPlainText_CarriesEveryIssueWithItsCode()
        {
            var report = new InteropReport();
            report.Dropped("triggers", "Triggers have no equivalent here.", "objects[17]");
            report.Approximated("ease_bounce", "Bounce became elastic.");

            var text = InteropTextService.ToPlainText(report);

            StringAssert.Contains("triggers", text);
            StringAssert.Contains("objects[17]", text);
            StringAssert.Contains("ease_bounce", text);
            StringAssert.Contains("Bounce became elastic.", text);
        }
    }
}