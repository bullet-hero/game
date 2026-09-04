using BH.Services.GameEditor.Utils;
using NUnit.Framework;

namespace BH.Services.GameEditor.Tests
{
    /// <summary>
    /// Which of the Beat window's buttons are live. The rule exists because ONE tapper now feeds two
    /// destinations that used to sit in two panels, so "which of these can I press right now" has to
    /// be answerable in one place rather than inferred from whichever panel happened to be open.
    /// </summary>
    [TestFixture]
    public class BeatCommitPolicyTests
    {
        private const int Enough = BeatTapMath.MinTaps;

        private static BeatCommitPolicy.State Resolve(int tapCount, bool hasFit, int selectedCount,
            int segmentCount = 0, bool validLevel = true, bool readOnly = false)
            => BeatCommitPolicy.Resolve(tapCount, hasFit, selectedCount, segmentCount, validLevel, readOnly);

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Resolve_NoTaps_CommitsNothingAndOffersNoTapCleanup()
        {
            var state = Resolve(0, hasFit: false, selectedCount: 0);

            Assert.AreEqual(BeatCommitAction.None, state.Action);
            Assert.IsFalse(state.CanCreateFromTaps);
            Assert.IsFalse(state.CanRetempoSelected);
            Assert.IsFalse(state.CanUndoTap);
            Assert.IsFalse(state.CanClearTaps);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Resolve_OneTap_CanBeTakenBackButCommitsNothing()
        {
            // One tap is a real gesture with nothing behind it: it must be undoable (otherwise a
            // misclick sticks) while committing nothing (one point describes no tempo).
            var state = Resolve(1, hasFit: false, selectedCount: 0);

            Assert.AreEqual(BeatCommitAction.None, state.Action);
            Assert.IsFalse(state.CanCreateFromTaps);
            Assert.IsTrue(state.CanUndoTap);
            Assert.IsTrue(state.CanClearTaps);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Resolve_EnoughTapsButNoFit_RefusesBothCommits()
        {
            // Taps taken while the track was paused all land on one frame: there are plenty of them
            // and they still describe no tempo. A different refusal from "too few".
            var state = Resolve(Enough + 4, hasFit: false, selectedCount: 1);

            Assert.AreEqual(BeatCommitAction.None, state.Action);
            Assert.IsFalse(state.CanCreateFromTaps);
            Assert.IsFalse(state.CanRetempoSelected);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Resolve_FitWithNothingSelected_CreatesAndCannotRetempo()
        {
            var state = Resolve(Enough, hasFit: true, selectedCount: 0);

            Assert.AreEqual(BeatCommitAction.CreateFromTaps, state.Action);
            Assert.IsTrue(state.CanCreateFromTaps);
            Assert.IsFalse(state.CanRetempoSelected);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Resolve_FitWithOneSelected_PrefersRetempoButStillAllowsCreate()
        {
            // Both stay pressable - the author may well want another segment while one is selected.
            // Only which of them the window presents as primary changes.
            var state = Resolve(Enough, hasFit: true, selectedCount: 1);

            Assert.AreEqual(BeatCommitAction.RetempoSelected, state.Action);
            Assert.IsTrue(state.CanRetempoSelected);
            Assert.IsTrue(state.CanCreateFromTaps);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Resolve_FitWithSeveralSelected_CannotRetempo()
        {
            // Re-tempo names ONE segment's Bpm and Offset; a multi-selection cannot answer it, the
            // same call InspectorKeyView's frame field makes.
            var state = Resolve(Enough, hasFit: true, selectedCount: 3);

            Assert.AreEqual(BeatCommitAction.CreateFromTaps, state.Action);
            Assert.IsFalse(state.CanRetempoSelected);
            Assert.IsTrue(state.CanCreateFromTaps);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Resolve_ReadOnly_BlocksEveryLevelEditButNotTapCleanup()
        {
            // Read-only is the history walk. Taps are session state and are not part of the level,
            // so taking them back has to stay available while the level is being rewound.
            var state = Resolve(Enough, hasFit: true, selectedCount: 1, segmentCount: 4, readOnly: true);

            Assert.AreEqual(BeatCommitAction.None, state.Action);
            Assert.IsFalse(state.CanCreateFromTaps);
            Assert.IsFalse(state.CanRetempoSelected);
            Assert.IsFalse(state.CanCreateAtPlayhead);
            Assert.IsFalse(state.CanClearAll);
            Assert.IsTrue(state.CanUndoTap);
            Assert.IsTrue(state.CanClearTaps);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Resolve_NoLevel_BlocksEveryLevelEdit()
        {
            var state = Resolve(Enough, hasFit: true, selectedCount: 1, segmentCount: 4, validLevel: false);

            Assert.AreEqual(BeatCommitAction.None, state.Action);
            Assert.IsFalse(state.CanCreateAtPlayhead);
            Assert.IsFalse(state.CanClearAll);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Resolve_ClearAll_FollowsSegmentCountNotTaps()
        {
            // Clearing the level's segments has nothing to do with the tap history - an empty level
            // offers nothing to clear however many taps are held.
            Assert.IsFalse(Resolve(Enough, true, 0, segmentCount: 0).CanClearAll);
            Assert.IsTrue(Resolve(0, false, 0, segmentCount: 1).CanClearAll);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Resolve_CreateAtPlayhead_NeedsOnlyAWritableLevel()
        {
            // The playhead button is not a tap destination: it exists precisely for the case where
            // the author has not tapped anything.
            Assert.IsTrue(Resolve(0, false, 0).CanCreateAtPlayhead);
        }
    }
}
