using UnityEngine;

namespace BH.Services.Shared.UI
{
    // THE AXIS DECIDES, not the distance, and that is the whole reason this type exists apart from
    // the service that drives it.
    //
    // A numeric field on a phone lives inside a ScrollView (the inspector is one, the level settings
    // are one), so the same finger stroke has to mean two different things: sideways it edits the
    // value, downwards it scrolls the panel. Resolving that with a plain distance threshold gets a
    // diagonal wrong in the only way that matters - a stroke of 6 px right and 6 px down measures
    // 8.5 px, crosses the threshold, and steals a scroll the author was clearly starting.
    //
    // So the FIRST AXIS TO CROSS THE THRESHOLD wins the gesture outright, and a tie goes to the
    // scroll. Losing an edit costs one more stroke; losing a scroll costs the author their place on
    // a panel taller than the screen.
    //
    // Rejection is TERMINAL for the life of the stroke. A finger that started downwards and then
    // curved sideways is still a scroll in progress - re-arming there would hand the value a jump
    // the size of however far the panel had already travelled.

    /// <summary> What a stroke has been decided to be. </summary>
    public enum ScrubPhase : byte
    {
        /// <summary> No stroke in progress. </summary>
        Idle,

        /// <summary> A stroke is being watched, but neither axis has crossed the threshold yet. </summary>
        Pending,

        /// <summary> The stroke is editing the value. </summary>
        Scrubbing,

        /// <summary> The stroke belongs to something else - a scroll, in every current caller. </summary>
        Rejected,
    }

    /// <summary>
    /// Decides whether one pointer stroke is a horizontal scrub, a vertical scroll, or a tap.
    /// Pure geometry: no <see cref="UnityEngine.UIElements.VisualElement"/>, no pointer capture.
    /// </summary>
    public struct ScrubGesture
    {
        /// <summary> Movement, in panel points, before a stroke commits to an axis. </summary>
        public const float DefaultThreshold = 8f;

        private Vector2 _start;
        private float _threshold;

        /// <summary> What this stroke has been decided to be. </summary>
        public ScrubPhase Phase { get; private set; }

        /// <summary> True while the stroke is editing a value. </summary>
        public bool IsScrubbing => Phase == ScrubPhase.Scrubbing;

        /// <summary> True while the stroke could still become either. </summary>
        public bool IsPending => Phase == ScrubPhase.Pending;

        /// <summary> Starts watching a stroke. A threshold of zero or less takes the default. </summary>
        public void Begin(Vector2 position, float threshold = DefaultThreshold)
        {
            _start = position;
            _threshold = threshold > 0f ? threshold : DefaultThreshold;
            Phase = ScrubPhase.Pending;
        }

        /// <summary> Feeds the stroke a new position and answers what it is now. </summary>
        public ScrubPhase Move(Vector2 position)
        {
            if (Phase != ScrubPhase.Pending) return Phase;

            var delta = position - _start;
            var x = Mathf.Abs(delta.x);
            var y = Mathf.Abs(delta.y);

            // Vertical is tested first, so a tie is a scroll - see the header.
            if (y >= _threshold && y >= x) Phase = ScrubPhase.Rejected;
            else if (x >= _threshold) Phase = ScrubPhase.Scrubbing;

            return Phase;
        }

        /// <summary> Ends the stroke. True when it never committed to an axis, i.e. it was a tap. </summary>
        public bool End()
        {
            var wasTap = Phase == ScrubPhase.Pending;
            Phase = ScrubPhase.Idle;
            return wasTap;
        }

        /// <summary> Drops the stroke without answering. A tap is never reported from here. </summary>
        public void Cancel() => Phase = ScrubPhase.Idle;
    }
}
