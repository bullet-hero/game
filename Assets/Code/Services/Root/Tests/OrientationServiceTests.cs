using BH.Core.Models;
using BH.Services.Root.Services;
using NUnit.Framework;
using UnityEngine.UIElements;

namespace BH.Services.Root.Tests
{
    // WHAT IS TESTABLE HERE IS THE CLASS WRITING, and only that. EditMode cannot vary Screen, so the
    // measurement and the lock - which are the two things that read it - are covered where they
    // actually live, as pure functions in Core's OrientationMath. This file owns the half that
    // touches a VisualElement: that exactly one of the two classes is ever present, that a flip
    // leaves no residue, and that Register/Unregister behave like SafeAreaService's.
    //
    // "Exactly one" is not tidiness. USS has no :not(), so `landscape` is the ONLY way to write a
    // rule that applies in landscape alone; if both classes could be present at once, every such
    // rule would silently also apply in portrait.

    public class OrientationServiceTests
    {
        private static OrientationService Service() => new(null, null);

        private static bool HasPortrait(VisualElement element)
            => element.ClassListContains(OrientationService.PortraitClass);

        private static bool HasLandscape(VisualElement element)
            => element.ClassListContains(OrientationService.LandscapeClass);

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void SetPortrait_LeavesExactlyOneClassOnTheRoot()
        {
            var service = Service();
            var root = new VisualElement();
            service.Register(root);

            service.SetPortrait(true);
            Assert.IsTrue(HasPortrait(root));
            Assert.IsFalse(HasLandscape(root));

            service.SetPortrait(false);
            Assert.IsFalse(HasPortrait(root));
            Assert.IsTrue(HasLandscape(root));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void SetPortrait_FlipsCleanlyAndRepeatedly()
        {
            var service = Service();
            var root = new VisualElement();
            service.Register(root);

            for (var i = 0; i < 4; i++)
            {
                var portrait = i % 2 == 0;
                service.SetPortrait(portrait);

                Assert.AreEqual(portrait, HasPortrait(root), $"pass {i}: portrait class");
                Assert.AreEqual(!portrait, HasLandscape(root), $"pass {i}: landscape class");
                Assert.AreEqual(portrait, service.IsPortrait, $"pass {i}: IsPortrait");
            }
        }

        // A root added after the orientation is already known must not wait for the next flip to be
        // marked - a screen loaded mid-session would otherwise carry neither class.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Register_MarksARootThatArrivedLate()
        {
            var service = Service();
            service.SetPortrait(true);

            var root = new VisualElement();
            service.Register(root);

            Assert.IsTrue(HasPortrait(root));
            Assert.IsFalse(HasLandscape(root));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Register_IsIdempotent()
        {
            var service = Service();
            var root = new VisualElement();

            service.Register(root);
            service.Register(root);
            service.SetPortrait(true);
            service.Unregister(root);
            service.SetPortrait(false);

            // One Unregister must be enough - a second registration would keep it being written to.
            Assert.IsTrue(HasPortrait(root), "the root was still being written after Unregister");
        }

        // Matching SafeAreaService.Unregister's documented behaviour: it stops writing, it does not
        // undo. A screen being torn down is about to be discarded anyway.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Unregister_LeavesTheClassesAsTheyAre()
        {
            var service = Service();
            var root = new VisualElement();
            service.Register(root);
            service.SetPortrait(true);

            service.Unregister(root);

            Assert.IsTrue(HasPortrait(root));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void RegisterAndUnregister_TolerateNull()
        {
            var service = Service();

            Assert.DoesNotThrow(() => service.Register(null));
            Assert.DoesNotThrow(() => service.Unregister(null));
        }

        // The _captured guard: a Dispose before anything was ever applied must not write Screen at
        // all, or an EditMode run would leave the Editor's own orientation moved.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Restore_BeforeAnyApply_DoesNothing()
        {
            var service = Service();

            Assert.DoesNotThrow(() => service.Restore());
            Assert.DoesNotThrow(() => service.Dispose());
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void SetContext_IsAcceptedBeforeAnyTick()
        {
            var service = Service();

            Assert.DoesNotThrow(() => service.SetContext(OrientationContext.Editor));
            Assert.DoesNotThrow(() => service.SetContext(OrientationContext.Shell));
        }
    }
}
