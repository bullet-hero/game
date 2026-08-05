using System.Linq;
using BH.Shared.Utils;
using NUnit.Framework;

namespace BH.Shared.Tests
{
    public class ReflectionUtilsTests
    {
        private interface IReflectionTestMarker
        {
        }

        private abstract class ReflectionTestAbstractBase : IReflectionTestMarker
        {
        }

        private class ReflectionTestConcreteA : ReflectionTestAbstractBase
        {
        }

        private class ReflectionTestConcreteB : IReflectionTestMarker
        {
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void GetImplementations_Generic_FindsConcreteImplementationsOfInterface()
        {
            var implementations = ReflectionUtils.GetImplementations<IReflectionTestMarker>().ToArray();

            Assert.Contains(typeof(ReflectionTestConcreteA), implementations);
            Assert.Contains(typeof(ReflectionTestConcreteB), implementations);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void GetImplementations_Generic_ExcludesAbstractTypes()
        {
            var implementations = ReflectionUtils.GetImplementations<IReflectionTestMarker>().ToArray();

            Assert.IsFalse(implementations.Contains(typeof(ReflectionTestAbstractBase)));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void GetImplementations_Generic_ExcludesTheRequestedTypeItself()
        {
            var implementations = ReflectionUtils.GetImplementations<ReflectionTestConcreteA>().ToArray();

            Assert.IsFalse(implementations.Contains(typeof(ReflectionTestConcreteA)));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void GetImplementations_ByType_MatchesGenericOverload()
        {
            var byGeneric = ReflectionUtils.GetImplementations<IReflectionTestMarker>().ToArray();
            var byType = ReflectionUtils.GetImplementations(typeof(IReflectionTestMarker)).ToArray();

            CollectionAssert.AreEquivalent(byGeneric, byType);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void GetUniqueInstances_CreatesOneInstancePerImplementation()
        {
            var instances = ReflectionUtils.GetUniqueInstances<IReflectionTestMarker>().ToArray();

            Assert.IsTrue(instances.Any(i => i is ReflectionTestConcreteA));
            Assert.IsTrue(instances.Any(i => i is ReflectionTestConcreteB));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void GetUniqueInstances_WithExplicitImplementationList_UsesOnlyThoseTypes()
        {
            var instances = ReflectionUtils
                .GetUniqueInstances<IReflectionTestMarker>(new[] { typeof(ReflectionTestConcreteB) })
                .ToArray();

            Assert.AreEqual(1, instances.Length);
            Assert.IsInstanceOf<ReflectionTestConcreteB>(instances[0]);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void AllTypes_ContainsTypesFromMultipleAssemblies()
        {
            // Sanity check that the static cache actually spans more than just this assembly -
            // e.g. it should include a core BCL type.
            Assert.Contains(typeof(string), ReflectionUtils.AllTypes);
            Assert.Contains(typeof(ReflectionTestConcreteA), ReflectionUtils.AllTypes);
        }
    }
}
