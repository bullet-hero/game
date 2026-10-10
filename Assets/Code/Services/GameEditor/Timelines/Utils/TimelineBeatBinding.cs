using System.Collections.Generic;
using BH.SDK.Models.Primitives;
using BH.Services.GameEditor.Services;
using BH.Services.Shared;

namespace BH.Services.GameEditor.Timelines.Utils
{
    // A plain helper each view owns (BaseTimelineView stays free of GameData). What a drag snaps to and what
    // is drawn come out of the SAME rebuild, not two collectors that happen to agree (cf.
    // TimelineMarkerMath).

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
            TimelineBeatMath.CollectGlobal(_gameData.Level.Game.Events.Beats, settings.Fps,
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
                _gameData.Level.Settings.Fps, Division, span, _beats);

            unchecked { _version++; }
        }

        public void Clear()
        {
            if (_beats.Count == 0) return;

            _beats.Clear();
            unchecked { _version++; }
        }

        /// <summary> Adds the grid to a drag's snap candidates only while beat snapping is on: the one place
        /// that switch is honoured (the grid stays visible either way). </summary>
        public void CollectSnapFrames(List<int> buffer)
        {
            if (!_toolMode.BeatSnapEnabled || buffer == null) return;

            for (var i = 0; i < _beats.Count; i++)
                TimelineSnapMath.AddCandidate(buffer, _beats[i].Frame);
        }
    }
}
