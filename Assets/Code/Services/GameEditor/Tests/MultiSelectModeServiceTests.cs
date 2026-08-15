using System.Collections.Generic;
using BH.Services.GameEditor.Services;
using BH.Services.GameEditor.Settings;
using NUnit.Framework;
using UniRx;
using UnityEngine;

namespace BH.Services.GameEditor.Tests
{
    // KeybindingsService is passed as null on purpose: it resolves its InputActions off
    // InputSystem.actions at field-initialisation time, which needs a configured project-wide input
    // asset. Anything reading ModifierHeld is therefore out of reach here - which still leaves the
    // two parts worth pinning: the transitions are idempotent and emit once (what stops the toolbar
    // button flickering and a listener rebuilding twice for one action), and a STICKY mode applies
    // without consulting a modifier at all, short-circuiting before it would touch keybindings.
    // That short circuit is not an implementation detail - it is what keeps touch working under
    // MultiSelectRequiresHold, where a finger has no key to hold.
    public class MultiSelectModeServiceTests
    {
        private static MultiSelectModeService Service(out List<bool> emitted)
        {
            // A fresh asset carries the field initialisers, so MultiSelectRequiresHold is the
            // shipped default (true) - which is the configuration the sticky short circuit matters in.
            var settings = ScriptableObject.CreateInstance<EditorSettings>();
            var service = new MultiSelectModeService(null, null, settings);
            var captured = new List<bool>();
            service.ModeChanged.Subscribe(captured.Add);
            emitted = captured;
            return service;
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void StartsInactive()
        {
            var service = Service(out var emitted);

            Assert.IsFalse(service.IsActive);
            Assert.AreEqual(0, emitted.Count);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Enter_IsIdempotent_EmitsOnce()
        {
            var service = Service(out var emitted);

            service.Enter();
            service.Enter();
            service.Enter();

            Assert.IsTrue(service.IsActive);
            Assert.AreEqual(new[] { true }, emitted.ToArray());
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Exit_IsIdempotent_AndSilentWhenAlreadyInactive()
        {
            var service = Service(out var emitted);

            service.Exit(); // never entered - nothing to report
            Assert.AreEqual(0, emitted.Count);

            service.Enter();
            service.Exit();
            service.Exit();

            Assert.IsFalse(service.IsActive);
            Assert.AreEqual(new[] { true, false }, emitted.ToArray());
        }

        // The touch path: a long press enters sticky, and sticky applies straight away even though
        // MultiSelectRequiresHold is on and no key is held.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Enter_Sticky_AppliesWithoutAModifier()
        {
            var service = Service(out _);

            service.Enter(sticky: true);

            Assert.IsTrue(service.IsActive);
            Assert.IsTrue(service.IsMultiSelectNow);
        }

        // Entering non-sticky first and long-pressing afterwards is the author asking for the mode
        // to stop depending on the key - the upgrade has to take even though Enter early-returns.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Enter_Sticky_UpgradesAnAlreadyActiveMode()
        {
            var service = Service(out var emitted);

            service.Enter();
            service.Enter(sticky: true);

            Assert.IsTrue(service.IsMultiSelectNow);
            Assert.AreEqual(new[] { true }, emitted.ToArray(), "still one transition, not two");
        }

        // Exit also drops stickiness, so a later plain Enter goes back to needing the modifier -
        // that half cannot be asserted here (it reaches ModifierHeld, hence keybindings), so this
        // pins the reachable half: a re-entered sticky mode applies again, and the round trip
        // reports exactly three transitions rather than collapsing any of them.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Exit_ThenReEnterSticky_AppliesAgain()
        {
            var service = Service(out var emitted);

            service.Enter(sticky: true);
            service.Exit();
            service.Enter(sticky: true);

            Assert.IsTrue(service.IsMultiSelectNow);
            Assert.AreEqual(new[] { true, false, true }, emitted.ToArray());
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Toggle_FlipsBothWays()
        {
            var service = Service(out var emitted);

            service.Toggle();
            Assert.IsTrue(service.IsActive);

            service.Toggle();
            Assert.IsFalse(service.IsActive);

            Assert.AreEqual(new[] { true, false }, emitted.ToArray());
        }
    }
}
