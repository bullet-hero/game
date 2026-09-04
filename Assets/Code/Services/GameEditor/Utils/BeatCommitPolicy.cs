namespace BH.Services.GameEditor.Utils
{
    /// <summary> What the Beat window's tapper can do with the taps it currently holds. </summary>
    public enum BeatCommitAction
    {
        /// <summary> Nothing yet - too few taps, or taps that describe no tempo. </summary>
        None = 0,

        /// <summary> Turn the taps into a new segment spanning first tap to last. </summary>
        CreateFromTaps = 1,

        /// <summary> Re-phase the one selected segment with them, leaving its span alone. </summary>
        RetempoSelected = 2,
    }

    // ONE tapper with TWO destinations, and this is what keeps them honest. The two used to live in
    // two panels over one shared history - the left panel's "Create from taps" and the inspector's
    // "Apply taps" - and because they were never on screen together the author had no way to see
    // that the same taps fed both, or which of them was available right now. Here both buttons are
    // side by side and this decides, in one place, which of them a given moment allows.
    //
    // Pure on purpose: every input is a number or a flag the window already has, so the rule is
    // testable without a level, a panel or a tap. Same shape as EditorInputRoles and PanelTabMath.

    /// <summary> Which of the Beat window's buttons are live, given the taps, the selection and the
    /// level. </summary>
    public static class BeatCommitPolicy
    {
        /// <summary> The enabled state of every button in the Beat window at once. </summary>
        public readonly struct State
        {
            /// <summary> The primary tap destination, or None when the taps cannot commit anywhere. </summary>
            public readonly BeatCommitAction Action;

            public readonly bool CanCreateFromTaps;
            public readonly bool CanRetempoSelected;
            public readonly bool CanUndoTap;
            public readonly bool CanClearTaps;
            public readonly bool CanCreateAtPlayhead;
            public readonly bool CanClearAll;

            public State(BeatCommitAction action, bool canCreateFromTaps, bool canRetempoSelected,
                bool canUndoTap, bool canClearTaps, bool canCreateAtPlayhead, bool canClearAll)
            {
                Action = action;
                CanCreateFromTaps = canCreateFromTaps;
                CanRetempoSelected = canRetempoSelected;
                CanUndoTap = canUndoTap;
                CanClearTaps = canClearTaps;
                CanCreateAtPlayhead = canCreateAtPlayhead;
                CanClearAll = canClearAll;
            }
        }

        /// <summary>
        /// Resolves every button's state.
        /// <paramref name="hasFit"/> is <c>BeatTapService.TryFit</c>'s answer - taps that all landed
        /// on one frame describe no tempo, which is a different refusal from having too few of them.
        /// <paramref name="selectedCount"/> is how many segments are selected: re-tempo names ONE
        /// segment, so a multi-selection cannot answer it any more than a keyframe's frame field can.
        /// </summary>
        public static State Resolve(int tapCount, bool hasFit, int selectedCount, int segmentCount,
            bool validLevel, bool readOnly)
        {
            // Clearing taps is a session gesture, not a level edit, so it survives read-only and a
            // level that will not load - the author can always take back what they tapped.
            var canUndoTap = tapCount > 0;
            var canClearTaps = tapCount > 0;

            if (!validLevel || readOnly)
                return new State(BeatCommitAction.None, false, false, canUndoTap, canClearTaps, false, false);

            var tapsCommit = tapCount >= BeatTapMath.MinTaps && hasFit;

            var canCreateFromTaps = tapsCommit;
            var canRetempoSelected = tapsCommit && selectedCount == 1;

            // With a segment selected the taps almost always mean "this one is off, here is the
            // right tempo" rather than "make another one" - so that is what the window offers first.
            // Both buttons stay live either way; only which one is the primary changes.
            var action = !tapsCommit ? BeatCommitAction.None
                : selectedCount == 1 ? BeatCommitAction.RetempoSelected
                : BeatCommitAction.CreateFromTaps;

            return new State(action, canCreateFromTaps, canRetempoSelected, canUndoTap, canClearTaps,
                true, segmentCount > 0);
        }
    }
}
