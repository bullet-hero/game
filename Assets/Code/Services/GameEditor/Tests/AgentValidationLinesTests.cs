using System.Collections.Generic;
using System.Linq;
using BH.SDK.Models;
using BH.SDK.Rules;
using BH.SDK.Validations;
using BH.Services.GameEditor.Agent;
using NUnit.Framework;

namespace BH.Services.GameEditor.Tests
{
    public class AgentValidationLinesTests
    {
        private static List<AgentFinding> Run(Level level, LevelMeta meta)
        {
            var facade = new ValidationFacade();
            return AgentValidationLines.Collect(facade.Validate(level), facade.Validate(meta));
        }

        private static Level Broken()
        {
            var level = new Level();
            level.Settings.Fps = int.MaxValue;
            level.Settings.FrameDuration = -7;
            return level;
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void AnEditThatBreaksARule_AddsFindings_TheSameLevelDoesNot()
        {
            var meta = new LevelMeta();
            var before = Run(new Level(), meta);
            var after = Run(Broken(), meta);

            Assert.IsEmpty(AgentValidationLines.NewSince(before, before));
            var added = AgentValidationLines.NewSince(before, after);
            Assert.IsNotEmpty(added);
            Assert.That(added.Select(finding => finding.Key), Is.Unique);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void Findings_AreOrderedMostSevereFirst_AndEachLineStartsWithItsRule()
        {
            var findings = Run(Broken(), new LevelMeta());

            for (var i = 1; i < findings.Count; i++)
            {
                var previous = findings[i - 1].Group == RuleGroup.None ? 9 : (int)findings[i - 1].Group;
                var current = findings[i].Group == RuleGroup.None ? 9 : (int)findings[i].Group;
                Assert.LessOrEqual(previous, current);
            }

            foreach (var finding in findings)
                StringAssert.StartsWith(finding.Key.Split('|')[0] + " ", finding.Line);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Format_PutsTheRuleFirst_AndKeyOf_IgnoresTheMessage()
        {
            Assert.AreEqual("rule_x Error level:a.b - msg",
                AgentValidationLines.Format("rule_x", RuleGroup.Error, "level", "a.b", "msg"));
            Assert.AreEqual("rule_x|meta|p", AgentValidationLines.KeyOf("rule_x", "meta", "p"));
        }
    }
}
