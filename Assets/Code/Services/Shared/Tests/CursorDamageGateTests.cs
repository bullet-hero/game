using BH.SDK.Models.Enums.Controls.Modes;
using BH.Services.Shared.Controls;
using NUnit.Framework;

namespace BH.Services.Shared.Tests
{
    // The gate is the whole cursor half of taking damage, and every question it answers is one a player
    // notices ("why did my cursor vanish", "why did it come back over there") - so each is a test rather
    // than something verified by getting hit in a level. Four bools in, one stage out, no engine state.

    /// <summary>
    /// CursorDamageGate: the three damage stages, the hold that keeps the cursor, the grab that takes it
    /// back mid-window, and the devices the whole thing deliberately ignores.
    /// </summary>
    public class CursorDamageGateTests
    {
        private const bool Pointer = true;
        private const bool Stick = false;
        private const bool Holding = true;
        private const bool Released = false;

        private static CursorDamageStage Idle(ref CursorDamageGate gate, bool holding = Released)
            => gate.Step(false, ControlMode.Absolute, Pointer, holding);

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Step_OutsideDamage_Passes()
        {
            var gate = new CursorDamageGate();

            Assert.AreEqual(CursorDamageStage.Pass, Idle(ref gate));
            Assert.IsFalse(gate.Hidden);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Step_DamageStartsWhileHolding_KeepsCursor()
        {
            var gate = new CursorDamageGate();
            Idle(ref gate, Holding);

            var stage = gate.Step(true, ControlMode.Absolute, Pointer, Holding);

            Assert.AreEqual(CursorDamageStage.Pass, stage);
            Assert.IsFalse(gate.Hidden);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Step_DamageStartsWhileReleased_HidesCursor()
        {
            var gate = new CursorDamageGate();
            Idle(ref gate);

            var stage = gate.Step(true, ControlMode.Absolute, Pointer, Released);

            Assert.AreEqual(CursorDamageStage.Hidden, stage);
            Assert.IsTrue(gate.Hidden);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Step_HeldCursorReleasedMidWindow_StaysVisible()
        {
            var gate = new CursorDamageGate();
            Idle(ref gate, Holding);
            gate.Step(true, ControlMode.Absolute, Pointer, Holding);

            // Stage 1 already decided this window keeps its cursor, and letting go inside it is the
            // ordinary idle path - not a second chance to hide one.
            var stage = gate.Step(true, ControlMode.Absolute, Pointer, Released);

            Assert.AreEqual(CursorDamageStage.Pass, stage);
            Assert.IsFalse(gate.Hidden);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Step_GrabbedMidWindow_RestoresImmediatelyAndStaysBack()
        {
            var gate = new CursorDamageGate();
            Idle(ref gate);
            gate.Step(true, ControlMode.Absolute, Pointer, Released);

            Assert.AreEqual(CursorDamageStage.Pass,
                gate.Step(true, ControlMode.Absolute, Pointer, Holding));
            Assert.IsFalse(gate.Hidden);

            // And letting go again inside the same window must not hide it a second time - the player
            // has taken the cursor back, which is what stage 2 means.
            Assert.AreEqual(CursorDamageStage.Pass,
                gate.Step(true, ControlMode.Absolute, Pointer, Released));
            Assert.IsFalse(gate.Hidden);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Step_WindowEndsWhileHidden_RestoresOnce()
        {
            var gate = new CursorDamageGate();
            Idle(ref gate);
            gate.Step(true, ControlMode.Absolute, Pointer, Released);
            gate.Step(true, ControlMode.Absolute, Pointer, Released);

            Assert.AreEqual(CursorDamageStage.Restore, Idle(ref gate));
            Assert.IsFalse(gate.Hidden);

            Assert.AreEqual(CursorDamageStage.Pass, Idle(ref gate));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Step_WindowEndsWhileGrabbed_PassesInsteadOfRestoring()
        {
            var gate = new CursorDamageGate();
            Idle(ref gate);
            gate.Step(true, ControlMode.Absolute, Pointer, Released);

            // The player's own gesture outranks putting the cursor back under the avatar.
            Assert.AreEqual(CursorDamageStage.Pass,
                gate.Step(false, ControlMode.Absolute, Pointer, Holding));
            Assert.IsFalse(gate.Hidden);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Step_NonPointerDevice_NeverHides()
        {
            var gate = new CursorDamageGate();
            gate.Step(false, ControlMode.Absolute, Stick, Holding);

            var stage = gate.Step(true, ControlMode.Absolute, Stick, Released);

            Assert.AreEqual(CursorDamageStage.Pass, stage);
            Assert.IsFalse(gate.Hidden);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Step_DirectionMode_NeverHides()
        {
            var gate = new CursorDamageGate();
            gate.Step(false, ControlMode.Direction, Pointer, Released);

            var stage = gate.Step(true, ControlMode.Direction, Pointer, Released);

            Assert.AreEqual(CursorDamageStage.Pass, stage);
            Assert.IsFalse(gate.Hidden);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Step_SwitchedToDirectionMidWindow_DropsSuppression()
        {
            var gate = new CursorDamageGate();
            Idle(ref gate);
            gate.Step(true, ControlMode.Absolute, Pointer, Released);

            var stage = gate.Step(true, ControlMode.Direction, Pointer, Released);

            Assert.AreEqual(CursorDamageStage.Pass, stage);
            Assert.IsFalse(gate.Hidden);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Step_RelativeMode_HidesAndRestoresLikeAbsolute()
        {
            var gate = new CursorDamageGate();
            gate.Step(false, ControlMode.Relative, Pointer, Released);

            Assert.AreEqual(CursorDamageStage.Hidden,
                gate.Step(true, ControlMode.Relative, Pointer, Released));
            Assert.AreEqual(CursorDamageStage.Restore,
                gate.Step(false, ControlMode.Relative, Pointer, Released));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Step_SecondWindow_DecidesOnItsOwn()
        {
            var gate = new CursorDamageGate();
            Idle(ref gate);
            gate.Step(true, ControlMode.Absolute, Pointer, Released);
            Idle(ref gate);

            // Held this time, so nothing is hidden - a previous window's answer must not carry over.
            var stage = gate.Step(true, ControlMode.Absolute, Pointer, Holding);

            Assert.AreEqual(CursorDamageStage.Pass, stage);
            Assert.IsFalse(gate.Hidden);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Reset_ClearsHiddenAndWindow()
        {
            var gate = new CursorDamageGate();
            Idle(ref gate);
            gate.Step(true, ControlMode.Absolute, Pointer, Released);

            gate.Reset();

            Assert.IsFalse(gate.Hidden);
            // The window is forgotten too, so the very next damage frame reads as a fresh stage 1.
            Assert.AreEqual(CursorDamageStage.Hidden,
                gate.Step(true, ControlMode.Absolute, Pointer, Released));
        }
    }
}
