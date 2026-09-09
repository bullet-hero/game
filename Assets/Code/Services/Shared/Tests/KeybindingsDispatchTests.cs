using System.Collections.Generic;
using BH.Services.Shared.Keybindings;
using NUnit.Framework;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Services.Shared.Tests
{
    // WHAT IS PINNED HERE IS RE-ENTRANCY, not input. A shortcut handler is allowed to change the
    // world - write a setting, open another screen - and both of those end in `Rebuild`, which
    // clears the very list the dispatch loop is walking. F11 does exactly that in the shipped game
    // (`FullscreenToggleService` writes `UserSettings.Graphics.Display`), and it threw
    // `InvalidOperationException: Collection was modified` out of `Tick` on every press, once per
    // frame, taking the whole keyboard down with it - including the Escape that would have closed
    // the error window it raised.
    //
    // The device half is deliberately not covered: producing a real key edge needs the Input
    // System's own test framework and an assembly reference to it, and it would pin Unity's
    // behaviour rather than ours. `DispatchPress` takes the predicate so this fixture can.
    [TestFixture]
    public class KeybindingsDispatchTests
    {
        private KeybindingsService _service;

        [SetUp]
        public void SetUp()
            => _service = new KeybindingsService(new GameData(), ShortcutContext.Global, new VisualElement());

        [TearDown]
        public void TearDown()
        {
            _service?.Dispose();
            _service = null;
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void DispatchPress_HandlerRebuildsMidWalk_DoesNotThrow()
        {
            using var _ = _service.On(ShortcutId.ToggleFullscreen).Subscribe(__ => _service.Rebuild());

            Assert.DoesNotThrow(() => _service.DispatchPress(_ => true));
        }

        // The remaining entries after a rebuild describe the state that no longer exists - the old
        // screen's context, the old bindings - so dropping them is the answer rather than the cost.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void DispatchPress_HandlerRebuildsMidWalk_StopsDispatchingThisFrame()
        {
            var fired = new List<string>();

            using var a = _service.On(ShortcutId.ToggleFullscreen).Subscribe(_ =>
            {
                fired.Add(ShortcutId.ToggleFullscreen);
                _service.Rebuild();
            });
            using var b = _service.On(ShortcutId.NavigateUp).Subscribe(_ => fired.Add(ShortcutId.NavigateUp));
            using var c = _service.On(ShortcutId.NavigateDown).Subscribe(_ => fired.Add(ShortcutId.NavigateDown));

            _service.DispatchPress(_ => true);

            Assert.That(fired.Count, Is.EqualTo(1),
                "A rebuild inside a handler must end the frame's dispatch, not merely survive it.");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void DispatchPress_WithoutARebuild_FiresEveryPressedShortcut()
        {
            var fired = new List<string>();

            using var a = _service.On(ShortcutId.NavigateUp).Subscribe(_ => fired.Add(ShortcutId.NavigateUp));
            using var b = _service.On(ShortcutId.NavigateDown).Subscribe(_ => fired.Add(ShortcutId.NavigateDown));

            _service.DispatchPress(_ => true);

            Assert.That(fired, Is.EquivalentTo(new[] { ShortcutId.NavigateUp, ShortcutId.NavigateDown }));
        }

        // The predicate is the only thing deciding what fired, which is what makes the guard above a
        // guard rather than a coincidence of everything being pressed at once.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void DispatchPress_FiresOnlyWhatThePredicateReports()
        {
            var fired = new List<string>();

            using var a = _service.On(ShortcutId.NavigateUp).Subscribe(_ => fired.Add(ShortcutId.NavigateUp));
            using var b = _service.On(ShortcutId.NavigateDown).Subscribe(_ => fired.Add(ShortcutId.NavigateDown));

            _service.DispatchPress(id => id == ShortcutId.NavigateDown);

            Assert.That(fired, Is.EquivalentTo(new[] { ShortcutId.NavigateDown }));
        }
    }
}
