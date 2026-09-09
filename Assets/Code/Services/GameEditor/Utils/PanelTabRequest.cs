using System;

namespace BH.Services.GameEditor.Utils
{
    /// <summary> What a caller of <see cref="PanelTabRequest.Poll"/> should do with the selection
    /// this frame. </summary>
    public enum PanelTabRequestState
    {
        /// <summary> Nothing is being waited on - resolve the selection normally. </summary>
        None = 0,

        /// <summary> The requested tab is available now; select it. </summary>
        Apply = 1,

        /// <summary> Still waiting on the requested tab - leave the selection exactly where it is,
        /// or the request is lost to a poll that ran before the tab could answer. </summary>
        Hold = 2,
    }

    // A REQUEST AND AN AVAILABILITY ARE MEASURED ONE STEP APART, and this is what bridges the gap.
    //
    // A right-panel tab is available exactly when its own view has hidden its placeholder, and
    // every one of those views writes that from a SCHEDULED rebind - one panel update after the
    // selection that caused it, so that five keys arriving together rebind once.
    // `EditorPanelsService` polls the placeholder from `Update`, which is one step EARLIER in the
    // same frame. So the poll that follows "select this key and show me its tab" reads the
    // placeholder of the PREVIOUS selection, finds the tab empty, and resolves the selection off
    // it; a second click on the same key then works, because by then the rebind has landed. That
    // was the whole of "the first click opens the panel on the wrong tab".
    //
    // Holding the request across that gap closes it for every tab at once, which is why it lives
    // here rather than in each view pushing its placeholder early: `any` means something different
    // in each of them (a bound audio track, a resolved EffectId), and an early answer the rebind
    // then contradicts is a tab header that appears and vanishes.

    /// <summary> A "select this tab" request that survives the tab not being ready to be selected
    /// yet, for a bounded number of polls. Pure state, no <c>TabView</c>. </summary>
    public sealed class PanelTabRequest
    {
        private readonly int _grace;

        private int _index = -1;
        private int _polls;

        /// <param name="grace"> Polls the request may go unanswered before it is dropped. The
        /// scheduled rebind lands on the next panel update, so one is the real number and anything
        /// above it is slack. </param>
        public PanelTabRequest(int grace)
        {
            if (grace < 0) throw new ArgumentOutOfRangeException(nameof(grace));
            _grace = grace;
        }

        /// <summary> Index being waited on, or -1. </summary>
        public int Index => _index;

        /// <summary> Asks for a tab. A second ask replaces the first outright - it is the caller
        /// changing their mind, and two pending tabs have no meaning. </summary>
        public void Request(int index)
        {
            _index = index;
            _polls = 0;
        }

        public void Clear()
        {
            _index = -1;
            _polls = 0;
        }

        /// <summary> Answers what to do with the selection this frame, and consumes the request as
        /// soon as it is answered either way. <paramref name="index"/> is meaningful only for
        /// <see cref="PanelTabRequestState.Apply"/>. </summary>
        public PanelTabRequestState Poll(ReadOnlySpan<bool> available, out int index)
        {
            index = _index;

            if (_index < 0) return PanelTabRequestState.None;

            // A request naming a tab that does not exist is a caller bug, not something to wait
            // out - it can never become available.
            if (_index >= available.Length)
            {
                Clear();
                return PanelTabRequestState.None;
            }

            if (available[_index])
            {
                Clear();
                return PanelTabRequestState.Apply;
            }

            // Dropped rather than held forever: a tab still empty after its own view has rebound
            // genuinely has nothing to show, and holding on would pin the panel to a hidden header.
            if (++_polls > _grace)
            {
                Clear();
                return PanelTabRequestState.None;
            }

            return PanelTabRequestState.Hold;
        }
    }
}
