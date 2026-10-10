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

    // A request and an availability are measured one step apart: a tab becomes available via a SCHEDULED
    // rebind while EditorPanelsService polls earlier in the frame and reads the PREVIOUS selection. Holding
    // the request across the gap fixes every tab at once (Docs/Editor/EDITOR_VIEWS.md).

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
