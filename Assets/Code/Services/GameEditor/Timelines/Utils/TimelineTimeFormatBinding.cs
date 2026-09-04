using BH.SDK.Models.Enums.Settings;
using BH.Services.Shared;

namespace BH.Services.GameEditor.Timelines.Utils
{
    /// <summary>
    /// What language a ruler counts in, asked per redraw rather than handed over at construction.
    /// </summary>
    public interface ITimelineTimeFormatSource
    {
        TimelineTimeFormat Format { get; }

        /// <summary> The open level's framerate - every time format is resolved against it. </summary>
        int Framerate { get; }
    }

    // A LIVE READ, not a copy taken in a constructor, and that is the one thing to keep about this
    // type: every other number a drawer's Config holds is authored on the EditorSettings asset and
    // cannot move while the editor runs, so the views read them once. This one is a player setting
    // and a level property, both of which change with the screen already open - the drawers redraw
    // on GameData.OnSettingsChanged and would otherwise redraw into a stale answer.

    /// <summary> One timeline's view of the author's time format and the level's framerate. </summary>
    public sealed class TimelineTimeFormatBinding : ITimelineTimeFormatSource
    {
        /// <summary> What a ruler counts in before any level is open. Nothing is drawn then; it only
        /// keeps the step math off a division by zero. </summary>
        public const int FallbackFramerate = 60;

        private readonly GameData _gameData;

        public TimelineTimeFormatBinding(GameData gameData)
        {
            _gameData = gameData;
        }

        public TimelineTimeFormat Format => _gameData.Settings.GameEditor.Timeline.TimeFormat;

        public int Framerate => _gameData.ValidLevel
            ? _gameData.Level.Settings.Framerate
            : FallbackFramerate;
    }
}
