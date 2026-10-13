using BH.SDK.Agent.Messages;
using BH.Services.GameEditor.Agent;
using NUnit.Framework;

namespace BH.Services.GameEditor.Tests
{
    // One reason per test: a drawn shape with exactly one fact turned against it.
    public class AgentExplainRulesTests
    {
        private static ExplainFacts Drawn() => new()
        {
            Id = 12,
            Frame = 120,
            Kind = ExplainKind.Shape,
            SpanStart = 100,
            SpanEnd = 160,
            Resolves = true,
            ResolvedStart = 100,
            ResolvedEnd = 160,
            HasParent = true,
            ParentId = 4,
            ParentPresent = true,
            InFrame = true,
            Active = true,
            OnCamera = true,
        };

        private static string Reason(ExplainFacts facts) => AgentExplainRules.Decide(facts).Reason;

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void NothingAgainstIt_IsDrawn()
        {
            var verdict = AgentExplainRules.Decide(Drawn());

            Assert.AreEqual(AgentExplainReason.Drawn, verdict.Reason);
            StringAssert.Contains("#12", verdict.Detail);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void FrameOutsideItsOwnSpan_IsOutsideSpan_NamingTheLastFrame()
        {
            var facts = Drawn();
            facts.Frame = 160;

            var verdict = AgentExplainRules.Decide(facts);

            Assert.AreEqual(AgentExplainReason.OutsideSpan, verdict.Reason);
            StringAssert.Contains("100-159", verdict.Detail);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void AncestorClipsTheFrame_IsResolvedAway()
        {
            var facts = Drawn();
            facts.ResolvedEnd = 110;

            Assert.AreEqual(AgentExplainReason.ResolvedAway, Reason(facts));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void NoFrameSurvives_IsResolvedAway()
        {
            var facts = Drawn();
            facts.Resolves = false;

            Assert.AreEqual(AgentExplainReason.ResolvedAway, Reason(facts));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ParentNotPresent_IsOrphan()
        {
            var facts = Drawn();
            facts.ParentPresent = false;

            Assert.AreEqual(AgentExplainReason.Orphan, Reason(facts));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void MissingFromAnOverflowedFrame_IsCapacityOverflow_OtherwiseNotInFrame()
        {
            var facts = Drawn();
            facts.InFrame = false;
            Assert.AreEqual(AgentExplainReason.NotInFrame, Reason(facts));

            facts.FrameOverflowed = true;
            Assert.AreEqual(AgentExplainReason.CapacityOverflow, Reason(facts));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Group_IsNotDrawable()
        {
            var facts = Drawn();
            facts.Kind = ExplainKind.Group;

            Assert.AreEqual(AgentExplainReason.NotDrawable, Reason(facts));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ZeroWidthOrHeight_IsZeroSize()
        {
            var facts = Drawn();
            facts.ZeroSize = true;

            Assert.AreEqual(AgentExplainReason.ZeroSize, Reason(facts));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void InactiveInHierarchy_IsInactive()
        {
            var facts = Drawn();
            facts.Active = false;

            Assert.AreEqual(AgentExplainReason.Inactive, Reason(facts));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ShapeWithoutAMesh_IsNoMesh()
        {
            var facts = Drawn();
            facts.NoMesh = true;

            Assert.AreEqual(AgentExplainReason.NoMesh, Reason(facts));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ZeroAlphaEverywhere_IsTransparent()
        {
            var facts = Drawn();
            facts.Transparent = true;

            Assert.AreEqual(AgentExplainReason.Transparent, Reason(facts));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void OutsideTheCamera_IsOffCamera()
        {
            var facts = Drawn();
            facts.OnCamera = false;

            Assert.AreEqual(AgentExplainReason.OffCamera, Reason(facts));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void DroppedFromItsPool_IsCapacityOverflow()
        {
            var facts = Drawn();
            facts.DroppedFromPool = true;

            Assert.AreEqual(AgentExplainReason.CapacityOverflow, Reason(facts));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TheEarlierReasonWins_WhenSeveralApply()
        {
            var facts = Drawn();
            facts.Active = false;
            facts.OnCamera = false;
            facts.ZeroSize = true;

            Assert.AreEqual(AgentExplainReason.ZeroSize, Reason(facts));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ACoverInFront_IsCovered_NamingTheCover_AndComesAfterEveryOtherReason()
        {
            var facts = Drawn();
            facts.CoveredBy = 7;
            facts.CoverLayer = 3;

            var verdict = AgentExplainRules.Decide(facts);
            Assert.AreEqual(AgentExplainReason.Covered, verdict.Reason);
            StringAssert.Contains("#7 (layer 3", verdict.Detail);

            facts.OnCamera = false;
            Assert.AreEqual(AgentExplainReason.OffCamera, Reason(facts));
        }
    }
}
