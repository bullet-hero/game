using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.Utils;
using NUnit.Framework;

namespace BH.Services.GameEditor.Tests
{
    public class PanelSwipeMathTests
    {
        private const float Tolerance = 1e-3f;

        private static readonly PanelRange Left = new(10f, 25f, 25f);
        private static readonly PanelRange Right = new(10f, 25f, 50f);
        private static readonly PanelRange Bottom = new(15f, 50f, 70f);

        // ==================== The shipped ranges ====================

        // Read off the ASSET, not off a fresh instance, and that is the whole point of the test:
        // the numbers in EditorSettings.asset are not the defaults in code (the right panel is 40
        // there against a code default of 25), and Min now DUPLICATES the width rather than being
        // derived from it - so the one failure mode this feature has left is the two drifting
        // apart. A Min under the width lets a swipe park a panel narrower than its layout survives;
        // a Max under it leaves no legal open width at all.
        //
        // `Services.GameEditor.Tests` is includePlatforms: ["Editor"], so AssetDatabase needs no
        // guard here.

        private const string SettingsAssetPath = "Assets/Settings/GameEditor/EditorSettings.asset";

        private static EditorSettings LoadShippedSettings()
        {
            var settings = UnityEditor.AssetDatabase.LoadAssetAtPath<EditorSettings>(SettingsAssetPath);
            Assert.IsNotNull(settings, $"the editor settings asset is missing at {SettingsAssetPath}");
            return settings;
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void ShippedRanges_MinIsTheAuthoredWidth()
        {
            var panels = LoadShippedSettings().Panels;

            Assert.AreEqual(panels.Left.Default, panels.Left.Min, Tolerance, "left");
            Assert.AreEqual(panels.Right.Default, panels.Right.Min, Tolerance, "right");
            Assert.AreEqual(panels.Bottom.Default, panels.Bottom.Min, Tolerance, "bottom");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void ShippedRanges_MaxNeverFallsBelowTheWidth()
        {
            var panels = LoadShippedSettings().Panels;

            Assert.GreaterOrEqual(panels.Left.Max, panels.Left.Min, "left");
            Assert.GreaterOrEqual(panels.Right.Max, panels.Right.Min, "right");
            Assert.GreaterOrEqual(panels.Bottom.Max, panels.Bottom.Min, "bottom");

            // The left panel is the one with no headroom at all, deliberately: the rest of the
            // editor is laid out against its width, so it is opened and closed and never resized.
            Assert.AreEqual(panels.Left.Min, panels.Left.Max, Tolerance);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void ShippedRanges_LeaveRoomForTheViewportWithEverythingOpen()
        {
            // Left and right are both fractions of the SCREEN and both may be dragged to their Max
            // at once; past 100 between them PanelLayoutMath starts clamping the left panel, which
            // is a silent answer to a question the settings should not be able to ask.
            var panels = LoadShippedSettings().Panels;

            Assert.Less(panels.Left.Max + panels.Right.Max, 100f);
        }

        // ==================== Resolve ====================

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Resolve_LeftPanelGrowsWithRightwardDrag()
        {
            Assert.AreEqual(35f, PanelSwipeMath.Resolve(25f, 100f, 1000f, PanelEdge.Left), Tolerance);
            Assert.AreEqual(15f, PanelSwipeMath.Resolve(25f, -100f, 1000f, PanelEdge.Left), Tolerance);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Resolve_RightAndBottomGrowAgainstTheDragSign()
        {
            // Both panels grow as the pointer travels toward the origin of their own axis - left for
            // the right panel, up for the bottom one, and a UI Toolkit y is already downward.
            Assert.AreEqual(35f, PanelSwipeMath.Resolve(25f, -100f, 1000f, PanelEdge.Right), Tolerance);
            Assert.AreEqual(60f, PanelSwipeMath.Resolve(50f, -100f, 1000f, PanelEdge.Bottom), Tolerance);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Resolve_ZeroSizedFrameChangesNothing()
        {
            // A drag that starts before the first layout pass has no frame to measure against, and
            // dividing by it would send the panel to infinity rather than nowhere.
            Assert.AreEqual(25f, PanelSwipeMath.Resolve(25f, 400f, 0f, PanelEdge.Left), Tolerance);
        }

        // ==================== Clamp ====================

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Clamp_StopsAtMaxAndAtZero()
        {
            Assert.AreEqual(50f, PanelSwipeMath.Clamp(80f, Right), Tolerance);
            Assert.AreEqual(70f, PanelSwipeMath.Clamp(90f, Bottom), Tolerance);
            Assert.AreEqual(0f, PanelSwipeMath.Clamp(-20f, Right), Tolerance);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Clamp_DoesNotStickAtMin()
        {
            // Min is a release decision, never a floor during the gesture - a swipe has to be able
            // to pull the panel shut in one motion instead of stopping short of it.
            Assert.AreEqual(4f, PanelSwipeMath.Clamp(4f, Right), Tolerance);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Clamp_LeftPanelHasNoHeadroomAboveItsDefault()
        {
            // Max == Default is what "the left panel stays as it was" is spelled as: it can be
            // narrowed and closed by a swipe, never widened.
            Assert.AreEqual(25f, PanelSwipeMath.Clamp(40f, Left), Tolerance);
        }

        // ==================== Release ====================

        // A panel may rest closed or anywhere in [Min, Max], and nowhere else. What lies between
        // is a band a drag crosses on its way to one of the two, so a release inside it resolves
        // to whichever edge is nearer rather than always to closed - dragging a panel almost to
        // its Min and letting go used to shut it, which reads as the gesture having failed.

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Release_NearZeroCloses()
        {
            Assert.AreEqual(0f, PanelSwipeMath.Release(2f, Right), Tolerance);
            Assert.AreEqual(0f, PanelSwipeMath.Release(0f, Right), Tolerance);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Release_JustUnderMinOpensToMin()
        {
            Assert.AreEqual(10f, PanelSwipeMath.Release(9.9f, Right), Tolerance);
            Assert.AreEqual(15f, PanelSwipeMath.Release(14f, Bottom), Tolerance);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Release_HalfOfMinAlreadyOpens()
        {
            // The tie, and it opens: half a threshold is already a deliberate reach for it.
            Assert.AreEqual(10f, PanelSwipeMath.Release(5f, Right), Tolerance);
            Assert.AreEqual(0f, PanelSwipeMath.Release(4.9f, Right), Tolerance);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Release_NeverRestsInsideTheInvalidBand()
        {
            // The invariant the three cases above are instances of, swept across the whole band.
            for (var percent = 0f; percent < Right.Min; percent += 0.25f)
            {
                var settled = PanelSwipeMath.Release(percent, Right);
                Assert.IsTrue(settled == 0f || settled >= Right.Min,
                    $"released at {percent} and settled at {settled}");
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Release_KeepsTheWidthItWasLetGoAt()
        {
            // The whole difference from a snapping toggle: 40% stays 40%.
            Assert.AreEqual(40f, PanelSwipeMath.Release(40f, Right), Tolerance);
            Assert.AreEqual(10f, PanelSwipeMath.Release(10f, Right), Tolerance);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Release_NeverExceedsMax()
        {
            Assert.AreEqual(70f, PanelSwipeMath.Release(120f, Bottom), Tolerance);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Release_RangeThatCannotBeSatisfiedCloses()
        {
            // A settings asset with Min above Max describes no open width at all; closing is the
            // only answer that does not park the panel somewhere its own release forbids.
            var impossible = new PanelRange(60f, 25f, 20f);
            Assert.AreEqual(0f, PanelSwipeMath.Release(20f, impossible), Tolerance);
        }

        // ==================== ResolveOpen ====================

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ResolveOpen_NothingRememberedTakesTheAuthoredDefault()
        {
            Assert.AreEqual(25f, PanelSwipeMath.ResolveOpen(0f, Right), Tolerance);
            Assert.AreEqual(50f, PanelSwipeMath.ResolveOpen(0f, Bottom), Tolerance);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ResolveOpen_RemembersWhatTheLastSwipeLeft()
        {
            Assert.AreEqual(42f, PanelSwipeMath.ResolveOpen(42f, Right), Tolerance);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ResolveOpen_ClampsARememberedWidthTheRangeNoLongerHolds()
        {
            // The authored numbers can move under a remembered width - it lives for the session,
            // they come from a settings asset.
            Assert.AreEqual(50f, PanelSwipeMath.ResolveOpen(80f, Right), Tolerance);
            Assert.AreEqual(10f, PanelSwipeMath.ResolveOpen(3f, Right), Tolerance);
        }

        // ==================== Rotation ====================

        // The arrow has exactly as many stable angles as the panel has stable states: 0 and 180.
        // Everything between belongs to the band between closed and Min, which the panel can only
        // be in while a finger is holding it there.

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Rotation_ClosedPointsOutwardAndMinIsFullyReversed()
        {
            Assert.AreEqual(0f, PanelSwipeMath.Rotation(0f, Right.Min), Tolerance);
            Assert.AreEqual(180f, PanelSwipeMath.Rotation(Right.Min, Right.Min), Tolerance);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Rotation_SweepsAcrossTheBandBelowMin()
        {
            Assert.AreEqual(90f, PanelSwipeMath.Rotation(5f, 10f), Tolerance);
            Assert.AreEqual(45f, PanelSwipeMath.Rotation(2.5f, 10f), Tolerance);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Rotation_EveryRestingWidthIsFullyTurned()
        {
            // The invariant the author asked for: a panel that has come to rest anywhere in
            // [Min, Max] shows a fully reversed arrow, whatever width inside it that happens to be.
            for (var percent = Right.Min; percent <= Right.Max; percent += 0.25f)
                Assert.AreEqual(180f, PanelSwipeMath.Rotation(percent, Right.Min), Tolerance,
                    $"resting at {percent}");

            Assert.AreEqual(180f, PanelSwipeMath.Rotation(Bottom.Max, Bottom.Min), Tolerance);
            Assert.AreEqual(180f, PanelSwipeMath.Rotation(Left.Default, Left.Min), Tolerance);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Rotation_ZeroMinDegradesToOpenOrClosed()
        {
            // A range with no band at all: every open width is fully turned, and only zero is not.
            Assert.AreEqual(0f, PanelSwipeMath.Rotation(0f, 0f), Tolerance);
            Assert.AreEqual(180f, PanelSwipeMath.Rotation(5f, 0f), Tolerance);
        }

        // ==================== Step ====================

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Step_ConvergesOntoTheTargetExactly()
        {
            var current = 0f;
            for (var i = 0; i < 120; i++)
                current = PanelSwipeMath.Step(current, 25f, 1f / 60f);

            Assert.AreEqual(25f, current, 0f); // exactly, not within a tolerance - it snaps
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Step_ReachesTheTargetInAboutTheAuthoredDuration()
        {
            var current = 0f;
            var frames = 0;
            while (current != 25f && frames < 600)
            {
                current = PanelSwipeMath.Step(current, 25f, 1f / 60f);
                frames++;
            }

            Assert.AreEqual(25f, current, 0f);
            Assert.Less(frames / 60f, PanelSwipeMath.AnimationDuration * 4f);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Step_IsFramerateIndependent()
        {
            // The editor ticks this, and a heavy level does not hold 60 - a per-frame fraction
            // would make the animation twice as slow at half the framerate.
            var fast = 0f;
            for (var i = 0; i < 12; i++) fast = PanelSwipeMath.Step(fast, 100f, 1f / 60f);

            var slow = 0f;
            for (var i = 0; i < 6; i++) slow = PanelSwipeMath.Step(slow, 100f, 1f / 30f);

            Assert.AreEqual(fast, slow, 0.5f);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Step_NonAdvancingClockMovesNothing()
        {
            Assert.AreEqual(4f, PanelSwipeMath.Step(4f, 25f, 0f), Tolerance);
        }
    }
}
