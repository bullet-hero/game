using BH.SDK.Models.Enums;
using BH.SDK.Models.Enums.Settings;
using BH.SDK.Models.Primitives;
using BH.Services.GameEditor.Models;
using NUnit.Framework;

namespace BH.Services.GameEditor.Tests
{
    /// <summary>
    /// HierarchyExpansion - which frame hierarchy rows are unfolded. The property under test is the
    /// storage INVARIANT rather than any single answer: the set holds only nodes that DISAGREE with
    /// what the current mode says about their KIND, so a press of the fold button is one write
    /// instead of one per node, and a node put back leaves no entry behind. Every case below is
    /// really a statement about that set, or about the mode the set is measured against.
    /// </summary>
    [TestFixture]
    public class HierarchyExpansionTests
    {
        private static ObjectId Id(int value) => new(value);

        private ObjectTypeMask _mask;
        private ExpansionMode _rung;
        private HierarchyExpansion _expansion;

        [SetUp]
        public void SetUp()
        {
            _mask = ObjectTypeMask.All & ~ObjectTypeMask.PrefabObject;
            _rung = ExpansionMode.Collapsed;
            _expansion = new HierarchyExpansion(() => _mask, () => _rung);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void New_IsCollapsedWithNoExceptions()
        {
            Assert.AreEqual(ExpansionMode.Collapsed, _expansion.Mode);
            Assert.AreEqual(ObjectTypeMask.None, _expansion.EffectiveMask);
            Assert.IsFalse(_expansion.IsExpanded(Id(1), ObjectType.RectObject));
            Assert.AreEqual(0, _expansion.ExceptionCount);
        }

        [TestCase(ExpansionMode.Expanded, ObjectTypeMask.All)]
        [TestCase(ExpansionMode.Collapsed, ObjectTypeMask.None)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TheTwoEndRungsIgnoreTheMaskEntirely(ExpansionMode mode, ObjectTypeMask expected)
        {
            _mask = ObjectTypeMask.ShapeObject;
            _expansion.SetMode(mode);

            Assert.AreEqual(expected, _expansion.EffectiveMask);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void PartialAnswersPerKind()
        {
            _expansion.SetMode(ExpansionMode.Partial);

            Assert.IsTrue(_expansion.IsExpanded(Id(1), ObjectType.RectObject));
            Assert.IsTrue(_expansion.IsExpanded(Id(2), ObjectType.ShapeObject));
            Assert.IsFalse(_expansion.IsExpanded(Id(3), ObjectType.PrefabObject));
        }

        // The whole reason the mask is a delegate: the settings screen writes it while an editor
        // window is already open, and the window has to answer differently on the very next read
        // with nobody having pushed anything into it.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ThePartialMaskIsReadEveryTime()
        {
            _expansion.SetMode(ExpansionMode.Partial);
            Assert.IsTrue(_expansion.IsExpanded(Id(1), ObjectType.ShapeObject));

            _mask = ObjectTypeMask.None;

            Assert.IsFalse(_expansion.IsExpanded(Id(1), ObjectType.ShapeObject));
        }

        // The camera and the local player are rows with no ObjectType, and a mode that did not
        // reach them would leave two rows open under a Collapse All.
        [TestCase(ExpansionMode.Expanded, true)]
        [TestCase(ExpansionMode.Partial, true)]
        [TestCase(ExpansionMode.Collapsed, false)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void AKindlessRowFollowsWhetherTheModeShowsAnything(ExpansionMode mode, bool expected)
        {
            _expansion.SetMode(mode);

            Assert.AreEqual(expected, _expansion.IsExpanded(Id(1)));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Set_AgainstTheKindsBase_StoresOneException()
        {
            _expansion.Set(Id(7), ObjectType.RectObject, true);

            Assert.IsTrue(_expansion.IsExpanded(Id(7), ObjectType.RectObject));
            Assert.AreEqual(1, _expansion.ExceptionCount);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Set_BackToTheKindsBase_RemovesTheException()
        {
            _expansion.Set(Id(7), ObjectType.RectObject, true);
            _expansion.Set(Id(7), ObjectType.RectObject, false);

            Assert.IsFalse(_expansion.IsExpanded(Id(7), ObjectType.RectObject));
            Assert.AreEqual(0, _expansion.ExceptionCount);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Set_ToTheValueItAlreadyHas_StoresNothing()
        {
            _expansion.Set(Id(7), ObjectType.RectObject, false); // already the base

            Assert.AreEqual(0, _expansion.ExceptionCount);
        }

        // The same id, two kinds, one mode - and in Partial the two disagree, which is exactly what
        // an exception written against the wrong kind would get silently backwards.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Set_ComparesAgainstTheKindItIsGiven()
        {
            _expansion.SetMode(ExpansionMode.Partial);

            _expansion.Set(Id(7), ObjectType.PrefabObject, true);
            Assert.AreEqual(1, _expansion.ExceptionCount);

            _expansion.Set(Id(7), ObjectType.RectObject, true);
            Assert.AreEqual(0, _expansion.ExceptionCount);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ExpandAll_MovesTheModeAndEmptiesTheSet()
        {
            _expansion.Set(Id(1), ObjectType.RectObject, true);
            _expansion.Set(Id(2), ObjectType.RectObject, true);

            _expansion.ExpandAll();

            Assert.AreEqual(ExpansionMode.Expanded, _expansion.Mode);
            Assert.AreEqual(0, _expansion.ExceptionCount);
            Assert.IsTrue(_expansion.IsExpanded(Id(1), ObjectType.RectObject));
            Assert.IsTrue(_expansion.IsExpanded(Id(999), ObjectType.PrefabObject)); // never touched
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void CollapseAll_MovesTheModeAndEmptiesTheSet()
        {
            _expansion.ExpandAll();
            _expansion.Set(Id(1), ObjectType.RectObject, false);

            _expansion.CollapseAll();

            Assert.AreEqual(ExpansionMode.Collapsed, _expansion.Mode);
            Assert.AreEqual(0, _expansion.ExceptionCount);
            Assert.IsFalse(_expansion.IsExpanded(Id(1), ObjectType.RectObject));
            Assert.IsFalse(_expansion.IsExpanded(Id(999), ObjectType.RectObject));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Set_AfterExpandAll_CollapsesOneNodeOnly()
        {
            _expansion.ExpandAll();
            _expansion.Set(Id(3), ObjectType.RectObject, false);

            Assert.IsFalse(_expansion.IsExpanded(Id(3), ObjectType.RectObject));
            Assert.IsTrue(_expansion.IsExpanded(Id(4), ObjectType.RectObject));
            Assert.AreEqual(1, _expansion.ExceptionCount);
        }

        // Three presses and the page is where it started - and it stays three even when the mask
        // makes the middle rung look like one of its neighbours, since a cycle whose length depends
        // on a setting two screens away is a cycle nobody can count.
        [TestCase(ObjectTypeMask.All)]
        [TestCase(ObjectTypeMask.None)]
        [TestCase(ObjectTypeMask.ShapeObject)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void CycleIsAlwaysThreeSteps(ObjectTypeMask mask)
        {
            _mask = mask;
            _expansion.SetMode(ExpansionMode.Expanded);

            _expansion.Cycle();
            Assert.AreEqual(ExpansionMode.Partial, _expansion.Mode);

            _expansion.Cycle();
            Assert.AreEqual(ExpansionMode.Collapsed, _expansion.Mode);

            _expansion.Cycle();
            Assert.AreEqual(ExpansionMode.Expanded, _expansion.Mode);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Cycle_ForgetsEveryException()
        {
            _expansion.Set(Id(1), ObjectType.RectObject, true);
            _expansion.Set(Id(2), ObjectType.ShapeObject, true);

            _expansion.Cycle();

            Assert.AreEqual(0, _expansion.ExceptionCount);
        }

        // What a moved mask runs: the rung is still the author's choice, but every exception was
        // written against a base that has just changed meaning.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ResetExceptions_KeepsTheMode()
        {
            _expansion.SetMode(ExpansionMode.Partial);
            _expansion.Set(Id(1), ObjectType.PrefabObject, true);

            _expansion.ResetExceptions();

            Assert.AreEqual(ExpansionMode.Partial, _expansion.Mode);
            Assert.AreEqual(0, _expansion.ExceptionCount);
        }

        // The invariant the whole type exists for: an id in the set NEVER agrees with its kind's
        // base, so IsExpanded is one lookup and the set can never grow to the size of the tree.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Exceptions_NeverHoldANodeThatAgreesWithItsKindsBase()
        {
            for (var i = 0; i < 32; i++)
                _expansion.Set(Id(i), KindOf(i), i % 3 != 0);
            for (var i = 0; i < 32; i += 2)
                _expansion.Set(Id(i), KindOf(i), i % 5 == 0);

            AssertInvariant();

            _expansion.ExpandAll();
            for (var i = 0; i < 32; i++)
                _expansion.Set(Id(i), KindOf(i), i % 4 == 0);

            AssertInvariant();
        }

        private static ObjectType KindOf(int i) => (ObjectType)(byte)(i % 5);

        private void AssertInvariant()
        {
            foreach (var objectId in _expansion.Exceptions)
            {
                var kind = KindOf(objectId.value);
                Assert.AreNotEqual(_expansion.IsExpandedByDefault(kind),
                    _expansion.IsExpanded(objectId, kind),
                    $"{objectId} is stored as an exception yet answers its kind's base");
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Clear_ReturnsToTheShippedMode()
        {
            _expansion.ExpandAll();
            _expansion.Set(Id(1), ObjectType.RectObject, false);

            _expansion.Clear();

            Assert.AreEqual(ExpansionMode.Collapsed, _expansion.Mode);
            Assert.AreEqual(0, _expansion.ExceptionCount);
            Assert.IsFalse(_expansion.IsExpanded(Id(1), ObjectType.RectObject));
        }

        // The timeline's own instance opens on the other rung, and Clear has to give it back that
        // one rather than the type's default.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Clear_ReturnsToTheRungThisInstanceWasBuiltOn()
        {
            var rung = ExpansionMode.Expanded;
            var timeline = new HierarchyExpansion(() => _mask, () => rung);

            timeline.CollapseAll();
            timeline.Clear();

            Assert.AreEqual(ExpansionMode.Expanded, timeline.Mode);
        }

        // THE RUNG IS PULLED, LIKE THE MASK, and Clear is its one reader: an author moving the
        // setting must not move a surface under their hands, so the new rung is taken the next
        // time the surface is reset rather than at the moment the dropdown changes.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Clear_TakesTheRungAsItReadsNow()
        {
            Assert.AreEqual(ExpansionMode.Collapsed, _expansion.Mode);

            _rung = ExpansionMode.Partial;
            Assert.AreEqual(ExpansionMode.Collapsed, _expansion.Mode);

            _expansion.Clear();
            Assert.AreEqual(ExpansionMode.Partial, _expansion.Mode);
        }
    }
}