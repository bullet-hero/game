using System.Collections.Generic;
using BH.SDK.Models.Primitives;
using BH.Services.GameEditor.Services;
using BH.Services.Shared;

namespace BH.Services.GameEditor.Timelines.Utils
{
    // Three timelines draw the same grid off the same level data, and a fourth (Local) draws it in
    // its own frame space - which is the whole of what a per-view copy of this would differ in. It
    // is a plain helper the view owns rather than a base-class member, for the reason every other
    // *Math type here is one: BaseTimelineView knows nothing about GameData, and teaching it would
    // put level access into the one class that has stayed free of it.
    //
    // What a drag snaps to and what is drawn come out of the SAME rebuild, not out of two collectors
    // that happen to agree - the pairing TimelineMarkerMath's header warns about is here made
    // structural instead.

    /// <summary> One timeline's view of the level's beat grid: what to draw, and what to snap to. </summary>
    public sealed class TimelineBeatBinding : ITimelineBeatSource
    {
        private readonly GameData _gameData;
        private readonly TimelineToolModeService _toolMode;

        private readonly List<TimelineBeat> _beats = new();
        private int _version;

        public TimelineBeatBinding(GameData gameData, TimelineToolModeService toolMode)
        {
            _gameData = gameData;
            _toolMode = toolMode;
        }

        int ITimelineBeatSource.BeatVersion => _version;
        IReadOnlyList<TimelineBeat> ITimelineBeatSource.Beats => _beats;

        // Always whole beats, never a subdivision: what a drag catches is exactly the grid the
        // author can see, and a finer invisible one would pull a clip onto a line that is not drawn
        // anywhere (see TimelineToolModeService's header on why the division setting is gone).
        private const int Division = 1;

        /// <summary> The grid in level frames, for a timeline whose own space that is. </summary>
        public void RebuildGlobal()
        {
            if (!_gameData.ValidLevel)
            {
                Clear();
                return;
            }

            var settings = _gameData.Level.Settings;
            TimelineBeatMath.CollectGlobal(_gameData.Level.Game.Events.Beats, settings.Framerate,
                Division, 0, settings.FrameDuration, _beats);

            unchecked { _version++; }
        }

        /// <summary> The grid rebased into a bound object's/track's own span. </summary>
        public void RebuildLocal(in FrameSpan span)
        {
            if (!_gameData.ValidLevel)
            {
                Clear();
                return;
            }

            TimelineBeatMath.CollectLocal(_gameData.Level.Game.Events.Beats,
                _gameData.Level.Settings.Framerate, Division, span, _beats);

            unchecked { _version++; }
        }

        public void Clear()
        {
            if (_beats.Count == 0) return;

            _beats.Clear();
            unchecked { _version++; }
        }

        /// <summary>
        /// Adds the grid to a drag's snap candidates - but only while beat snapping is on. This is
        /// the one place that switch is honoured: the grid stays visible either way, since seeing
        /// where the music is and being pulled onto it are two different requests.
        /// </summary>
        public void CollectSnapFrames(List<int> buffer)
        {
            if (!_toolMode.BeatSnapEnabled || buffer == null) return;

            for (var i = 0; i < _beats.Count; i++)
                TimelineSnapMath.AddCandidate(buffer, _beats[i].Frame);
        }
    }
}
