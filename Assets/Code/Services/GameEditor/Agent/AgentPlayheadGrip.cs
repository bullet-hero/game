using BH.Services.Shared.Agent;

namespace BH.Services.GameEditor.Agent
{
    /// <summary> The shared playhead as a capture sees it, so the restore rules are testable without a
    /// player. </summary>
    public interface IAgentPlayhead
    {
        /// <summary> The playhead's exact time, in seconds. </summary>
        float Time { get; }

        /// <summary> Whether the level is playing. </summary>
        bool Playing { get; }

        /// <summary> Moves to <paramref name="frame"/> and stops playback there. </summary>
        void SeekPaused(int frame);

        /// <summary> Puts back a time and a play state read earlier. </summary>
        void Restore(float time, bool playing);
    }

    /// <summary> What a capture left the playhead doing. </summary>
    public enum AgentPlayheadOutcome
    {
        /// <summary> The capture never moved it. </summary>
        Untouched,

        /// <summary> Back where the author left it, playing if it was. </summary>
        Returned,

        /// <summary> On the last captured frame, paused. </summary>
        FollowedAi,

        /// <summary> The author took it during the capture; it stays where they put it. </summary>
        LeftToAuthor,
    }

    // The author's touch wins: once preempted, the grip makes no further call on the playhead at all.

    /// <summary> One capture's hold on the playhead: the state taken at the start, every seek, and the one
    /// decision at the end - return, stay, or leave it to the author. </summary>
    public sealed class AgentPlayheadGrip
    {
        private readonly IAgentPlayhead _playhead;
        private readonly PlayheadAfterCapture _after;

        private float _time;
        private bool _playing;
        private bool _taken;
        private bool _released;

        public AgentPlayheadGrip(IAgentPlayhead playhead, PlayheadAfterCapture after)
        {
            _playhead = playhead;
            _after = after;
        }

        /// <summary> Set by <see cref="Preempt"/>; no seek or restore happens after it. </summary>
        public bool Preempted { get; private set; }

        /// <summary> The last frame sought, or null before the first seek. </summary>
        public int? LastFrame { get; private set; }

        /// <summary> Remembers where the playhead is and whether it plays. Call once, first. </summary>
        public void Take()
        {
            if (_taken) return;

            _time = _playhead.Time;
            _playing = _playhead.Playing;
            _taken = true;
        }

        /// <summary> Seeks, paused. False once preempted or released, and nothing moves. </summary>
        public bool Seek(int frame)
        {
            if (!_taken || _released || Preempted) return false;

            _playhead.SeekPaused(frame);
            LastFrame = frame;
            return true;
        }

        /// <summary> The author moved in; the playhead is theirs from now on. </summary>
        public void Preempt() => Preempted = true;

        /// <summary> Ends the hold: returns, stays or leaves the playhead per the setting and the preempt.
        /// Only the first call acts. </summary>
        public AgentPlayheadOutcome Release()
        {
            if (!_taken || _released) return AgentPlayheadOutcome.Untouched;
            _released = true;

            if (Preempted) return AgentPlayheadOutcome.LeftToAuthor;
            if (LastFrame == null) return AgentPlayheadOutcome.Untouched;
            if (_after == PlayheadAfterCapture.FollowAi) return AgentPlayheadOutcome.FollowedAi;

            _playhead.Restore(_time, _playing);
            return AgentPlayheadOutcome.Returned;
        }
    }
}
