using BH.Services.Shared.Agent;

namespace BH.Services.GameEditor.Agent
{
    /// <summary> The shared playhead as <c>music.play</c> drives it: a capture's playhead that can also run.
    /// </summary>
    public interface IAgentTransport : IAgentPlayhead
    {
        /// <summary> The frame under the playhead. </summary>
        int Frame { get; }

        /// <summary> Starts playback from where the playhead is. </summary>
        void Play();

        /// <summary> Stops playback where the playhead is. </summary>
        void Pause();
    }

    /// <summary> Where one tick of a <see cref="AgentPlayRun"/> left it. </summary>
    public enum AgentPlayState
    {
        Playing,
        Finished,
        Preempted,
    }

    // The run's own playback is not the author's: the caller asks about the author with the AI's playback
    // left out (UserActivityMonitor.HoldPlayback), and a pause it did not make is the author's.

    /// <summary> One <c>music.play</c>: seek to the start, play, stop on the end frame, and the decision each
    /// tick - go on, finished, or the author took over (then the sound the AI started stops where it is
    /// and the playhead is theirs). The restore at the end is <see cref="AgentPlayheadGrip"/>'s. </summary>
    public sealed class AgentPlayRun
    {
        private readonly IAgentTransport _transport;
        private readonly AgentPlayheadGrip _grip;
        private int _last;

        public AgentPlayRun(IAgentTransport transport, PlayheadAfterCapture after, int from, int to)
        {
            _transport = transport;
            _grip = new AgentPlayheadGrip(transport, after);
            From = from;
            To = to;
        }

        public int From { get; }

        public int To { get; }

        /// <summary> True once the author took over. </summary>
        public bool Preempted => _grip.Preempted;

        /// <summary> True between <see cref="Start"/> and the end of the range. </summary>
        public bool Running { get; private set; }

        /// <summary> Remembers the playhead, seeks to <see cref="From"/> and plays. </summary>
        public void Start()
        {
            _grip.Take();
            if (!_grip.Seek(From)) return;

            _transport.Play();
            _last = From;
            Running = true;
        }

        /// <summary> One tick's decision. <paramref name="authorBusy"/> is the author's state without the
        /// run's own playback. </summary>
        public AgentPlayState Tick(bool authorBusy)
        {
            if (Preempted) return AgentPlayState.Preempted;
            if (!Running) return AgentPlayState.Finished;
            if (authorBusy) return Preempt();

            var frame = _transport.Frame;
            if (frame >= To)
            {
                Running = false;
                _grip.Seek(To);
                return AgentPlayState.Finished;
            }

            // A pause the run did not make, or a jump back (a seek, a loop wrap), is the author's.
            if (!_transport.Playing || frame < _last) return Preempt();

            _last = frame;
            return AgentPlayState.Playing;
        }

        /// <summary> The author moved in: the AI's sound stops where it is, and nothing else moves.
        /// </summary>
        public AgentPlayState Preempt()
        {
            if (Preempted) return AgentPlayState.Preempted;

            _grip.Preempt();
            if (Running && _transport.Playing) _transport.Pause();
            Running = false;
            return AgentPlayState.Preempted;
        }

        /// <summary> Ends the run: a playback still going (a cancelled call) stops first, then the grip
        /// returns, stays or leaves the playhead. Only the first call acts. </summary>
        public AgentPlayheadOutcome Release()
        {
            if (Running && !Preempted && _transport.Playing) _transport.Pause();
            Running = false;
            return _grip.Release();
        }
    }
}
