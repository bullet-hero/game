using BH.SDK.Models.Primitives;
using BH.Services.GameEditor.Models;
using NUnit.Framework;

namespace BH.Services.GameEditor.Tests
{
    /// <summary>
    /// HierarchyExpansion - which frame hierarchy rows are unfolded. The property under test is the
    /// storage INVARIANT rather than any single answer: the set holds only nodes that DISAGREE with
    /// the current default, so "expand all" is one write instead of one per node, and a node put
    /// back to the default leaves no entry behind. Every case below is really a statement about
    /// that set.
    /// </summary>
    [TestFixture]
    public class HierarchyExpansionTests
    {
        private static ObjectId Id(int value) => new(value);

        private HierarchyExpansion _expansion;

        [SetUp]
        public void SetUp() => _expansion = new HierarchyExpansion();

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void New_IsCollapsedWithNoExceptions()
        {
            Assert.IsFalse(_expansion.DefaultExpanded);
            Assert.IsFalse(_expansion.IsExpanded(Id(1)));
            Assert.AreEqual(0, _expansion.ExceptionCount);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Set_AgainstTheDefault_StoresOneException()
        {
            _expansion.Set(Id(7), true);

            Assert.IsTrue(_expansion.IsExpanded(Id(7)));
            Assert.AreEqual(1, _expansion.ExceptionCount);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Set_BackToTheDefault_RemovesTheException()
        {
            _expansion.Set(Id(7), true);
            _expansion.Set(Id(7), false);

            Assert.IsFalse(_expansion.IsExpanded(Id(7)));
            Assert.AreEqual(0, _expansion.ExceptionCount);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Set_ToTheValueItAlreadyHas_StoresNothing()
        {
            _expansion.Set(Id(7), false); // already the default

            Assert.AreEqual(0, _expansion.ExceptionCount);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ExpandAll_FlipsTheDefaultAndEmptiesTheSet()
        {
            _expansion.Set(Id(1), true);
            _expansion.Set(Id(2), true);

            _expansion.ExpandAll();

            Assert.IsTrue(_expansion.DefaultExpanded);
            Assert.AreEqual(0, _expansion.ExceptionCount);
            Assert.IsTrue(_expansion.IsExpanded(Id(1)));
            Assert.IsTrue(_expansion.IsExpanded(Id(999))); // a node nobody ever touched
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void CollapseAll_FlipsTheDefaultAndEmptiesTheSet()
        {
            _expansion.ExpandAll();
            _expansion.Set(Id(1), false);

            _expansion.CollapseAll();

            Assert.IsFalse(_expansion.DefaultExpanded);
            Assert.AreEqual(0, _expansion.ExceptionCount);
            Assert.IsFalse(_expansion.IsExpanded(Id(1)));
            Assert.IsFalse(_expansion.IsExpanded(Id(999)));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Set_AfterExpandAll_CollapsesOneNodeOnly()
        {
            _expansion.ExpandAll();
            _expansion.Set(Id(3), false);

            Assert.IsFalse(_expansion.IsExpanded(Id(3)));
            Assert.IsTrue(_expansion.IsExpanded(Id(4)));
            Assert.AreEqual(1, _expansion.ExceptionCount);
        }

        // The invariant the whole type exists for: an id in the set NEVER agrees with the default,
        // so IsExpanded is one lookup and the set can never grow to the size of the tree.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Exceptions_NeverHoldANodeThatAgreesWithTheDefault()
        {
            for (var i = 0; i < 32; i++)
                _expansion.Set(Id(i), i % 3 != 0);
            for (var i = 0; i < 32; i += 2)
                _expansion.Set(Id(i), i % 5 == 0);

            AssertInvariant();

            _expansion.ExpandAll();
            for (var i = 0; i < 32; i++)
                _expansion.Set(Id(i), i % 4 == 0);

            AssertInvariant();
        }

        private void AssertInvariant()
        {
            foreach (var objectId in _expansion.Exceptions)
                Assert.AreNotEqual(_expansion.DefaultExpanded, _expansion.IsExpanded(objectId),
                    $"{objectId} is stored as an exception yet answers the default");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Clear_ReturnsToTheShippedDefault()
        {
            _expansion.ExpandAll();
            _expansion.Set(Id(1), false);

            _expansion.Clear();

            Assert.IsFalse(_expansion.DefaultExpanded);
            Assert.AreEqual(0, _expansion.ExceptionCount);
            Assert.IsFalse(_expansion.IsExpanded(Id(1)));
        }
    }
}
