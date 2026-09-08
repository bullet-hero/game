using BH.SDK.Interop;
using BH.Services.GameEditor.Utils;
using NUnit.Framework;

namespace BH.Services.GameEditor.Tests
{
    // The report window is the one place a conversion's losses reach a person, and everything it
    // shows is derived from a machine-facing code. These pin the derivation rather than the wording:
    // what has to hold is that a code becomes readable text, that a count and a path are only shown
    // when they mean something, and that the copy button produces the whole report rather than what
    // happens to fit on screen.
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

            var summary = InteropTextService.Summary(report, "Afterbeat import");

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
            report.Dropped("triggers", "Afterbeat triggers have no equivalent here.", "objects[17]");
            report.Approximated("ease_bounce", "Bounce became elastic.");

            var text = InteropTextService.ToPlainText(report);

            StringAssert.Contains("triggers", text);
            StringAssert.Contains("objects[17]", text);
            StringAssert.Contains("ease_bounce", text);
            StringAssert.Contains("Bounce became elastic.", text);
        }
    }
}