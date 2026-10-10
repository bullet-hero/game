using System.Collections.Generic;
using BH.Services.GameEditor.Services;
using BH.Services.Shared;
using NUnit.Framework;
using UniRx;

namespace BH.Services.GameEditor.Tests
{
    // KeybindingsService is null (it resolves InputSystem.actions at field init): transitions emit once and a
    // STICKY mode applies without a modifier, which is what keeps touch working under
    // MultiSelectRequiresHold.
    public class MultiSelectModeServiceTests
    {
        private static MultiSelectModeService Service(out List<bool> emitted) =>
            Service(out emitted, out _);

        private static MultiSelectModeService Service(out List<bool> emitted, out GameData gameData)
        {
            // A fresh GameData carries UserSettings' own defaults, so MultiSelectRequiresHold is the
            // shipped default (true) - which is the configuration the sticky short circuit matters in.
            gameData = new GameData();
            var service = new MultiSelectModeService(null, null, gameData);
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

        // Exit also drops stickiness, which needs ModifierHeld; the reachable half is that a re-entered mode
        // applies again.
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

        // With the setting OFF the mode applies on its own, so no modifier is consulted (reachable in
        // EditMode).
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void RequiresHoldOff_AppliesWithoutAModifier()
        {
            var service = Service(out _, out var gameData);
            gameData.Settings.GameEditor.Selection.MultiRequiresHold = false;

            service.Enter(); // non-sticky: only the setting can make this apply
            Assert.IsTrue(service.IsMultiSelectNow);

            // And it stays a MODE rather than a permanent state - leaving still turns it off.
            service.Exit();
            Assert.IsFalse(service.IsMultiSelectNow);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void RequiresHoldOff_InactiveModeStillDoesNotApply()
        {
            var service = Service(out _, out var gameData);
            gameData.Settings.GameEditor.Selection.MultiRequiresHold = false;

            Assert.IsFalse(service.IsMultiSelectNow);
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
