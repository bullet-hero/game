using System.Collections.Generic;
using BH.SDK.Rules;
using BH.SDK.Rules.Attributes;
using BH.SDK.Validations;
using BH.SDK.Validations.Graph;
using BH.Services.GameEditor.Models;
using BH.Services.GameEditor.Utils;
using NUnit.Framework;

namespace BH.Services.GameEditor.Tests
{
    /// <summary>
    /// RuleIssueFormatter: how a rule or graph finding reads as one row of the Rules tab.
    /// </summary>
    public class RuleIssueFormatterTests
    {
        [RuleContainer]
        private class Model
        {
            [RuleMinValue(10)]
            public int Value { get; set; }

            public List<int> Items { get; set; } = new();
        }

        private static RuleIssue CreateIssue(Model model)
        {
            var property = typeof(Model).GetProperty(nameof(Model.Value));
            return new RuleIssue(new RuleMinValueAttribute(10), RuleContext.ForRoot(model),
                new List<RulePath> { new(property) });
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TestFormatValueNull()
        {
            Assert.AreEqual(RuleIssueFormatter.NullValue, RuleIssueFormatter.FormatValue(null));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TestFormatValuePrimitive()
        {
            Assert.AreEqual("42", RuleIssueFormatter.FormatValue(42));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TestFormatValueCollectionReportsCount()
        {
            Assert.AreEqual("Count = 3", RuleIssueFormatter.FormatValue(new List<int> { 1, 2, 3 }));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TestFormatValueLongTextIsElided()
        {
            var text = new string('a', RuleIssueFormatter.MaxValueLength + 20);
            var formatted = RuleIssueFormatter.FormatValue(text);

            Assert.AreEqual(RuleIssueFormatter.MaxValueLength + 3, formatted.Length);
            StringAssert.EndsWith("...", formatted);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TestBuildEntryFromRuleIssue()
        {
            var entry = RuleIssueFormatter.BuildEntry(CreateIssue(new Model { Value = 3 }), RuleRoot.Meta);

            Assert.AreEqual("rule_min_value", entry.NameKey);
            Assert.AreEqual(RuleRoot.Meta, entry.Root);
            Assert.AreEqual("3", entry.Value);
            Assert.IsTrue(entry.CanFix);
            Assert.IsFalse(entry.IsGraph);
            StringAssert.Contains(nameof(Model.Value), entry.Path);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TestBuildEntryFromGraphIssue()
        {
            var issue = new GraphIssue(GraphRule.ParentCycle, RuleGroup.Error, "Game.Objects[1]", "loops back");
            var entry = RuleIssueFormatter.BuildEntry(issue);

            Assert.AreEqual("graph_parent_cycle", entry.NameKey);
            Assert.AreEqual(RuleRoot.Level, entry.Root);
            Assert.AreEqual("Game.Objects[1]", entry.Path);
            Assert.AreEqual("loops back", entry.Message);
            Assert.IsTrue(entry.IsGraph);
            Assert.IsFalse(entry.CanFix);
        }

        // A repair that removes the entry a deeper finding pointed at leaves that finding's trace
        // unresolvable. Reading it must degrade to a placeholder, not throw out of the list rebuild.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TestFormatIssueValueOfBrokenTraceDoesNotThrow()
        {
            var property = typeof(Model).GetProperty(nameof(Model.Items));
            var issue = new RuleIssue(new RuleMinValueAttribute(10), RuleContext.ForRoot(new Model()),
                new List<RulePath> { new(property, 5) });

            Assert.AreEqual(RuleIssueFormatter.GoneValue, RuleIssueFormatter.FormatIssueValue(issue));
        }
    }
}
