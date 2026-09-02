using BH.Services.Shared.Build;
using NUnit.Framework;
using UnityEngine;

namespace BH.Services.Shared.Tests
{
    // The resolver is a static hook, and the hazard a static carries into a test run is that a leak
    // reaches every test after it - including BuildProfileAuditTests, which shares this assembly. So
    // the real installed resolver is captured and put back in TearDown, and every case here sets its
    // own.

    /// <summary> Which spec a run ends up with. </summary>
    public class BuildSpecResolverTests
    {
        private System.Func<BuildSpec> _installed;
        private BuildSpec _assigned;
        private BuildSpec _resolved;

        [SetUp]
        public void SetUp()
        {
            _installed = BuildSpecResolver.EditorResolver;
            _assigned = ScriptableObject.CreateInstance<BuildSpec>();
            _resolved = ScriptableObject.CreateInstance<BuildSpec>();
        }

        [TearDown]
        public void TearDown()
        {
            BuildSpecResolver.EditorResolver = _installed;
            Object.DestroyImmediate(_assigned);
            Object.DestroyImmediate(_resolved);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Resolve_WithNoResolverInstalled_ReturnsTheAssignedSpec()
        {
            BuildSpecResolver.EditorResolver = null;
            Assert.That(BuildSpecResolver.Resolve(_assigned), Is.SameAs(_assigned));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Resolve_PrefersTheResolverOverTheAssignedSpec()
        {
            BuildSpecResolver.EditorResolver = () => _resolved;
            Assert.That(BuildSpecResolver.Resolve(_assigned), Is.SameAs(_resolved));
        }

        // The scene's own field is the last word, not a value to be replaced by nothing: a machine
        // whose active target has no spec must still boot with whatever was assigned.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Resolve_WhenTheResolverAnswersNothing_FallsBackToTheAssignedSpec()
        {
            BuildSpecResolver.EditorResolver = () => null;
            Assert.That(BuildSpecResolver.Resolve(_assigned), Is.SameAs(_assigned));
        }

        // A spec asset destroyed since the resolver last looked reads as null through Unity's own
        // operator while still being a non-null reference. Falling through on it is what stops a
        // destroyed object reaching BuildSpecService.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Resolve_WhenTheResolvedSpecWasDestroyed_FallsBackToTheAssignedSpec()
        {
            var destroyed = ScriptableObject.CreateInstance<BuildSpec>();
            Object.DestroyImmediate(destroyed);

            BuildSpecResolver.EditorResolver = () => destroyed;
            Assert.That(BuildSpecResolver.Resolve(_assigned), Is.SameAs(_assigned));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Resolve_WithNothingAssignedAndNoResolver_ReturnsNull()
        {
            BuildSpecResolver.EditorResolver = null;
            Assert.That(BuildSpecResolver.Resolve(null), Is.Null);
        }
    }
}
