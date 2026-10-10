using System;
using System.Collections.Generic;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Events;
using BH.SDK.Rules;
using BH.Services.GameEditor.Models;
using BH.Services.GameEditor.Utils;

namespace BH.Services.GameEditor.Agent.Steps
{
    /// <summary> The level-wide key tracks as the AI names them: an owner (<c>camera</c>, <c>game</c>,
    /// <c>player</c>, <c>post</c>) and a track within it. Their frames are global, as in the file. </summary>
    public static class AgentLevelTracks
    {
        public const string Camera = "camera";
        public const string Game = "game";
        public const string Player = "player";
        public const string Post = "post";

        private static readonly Dictionary<string, Dictionary<string, KeyTrack>> ByOwner =
            new(StringComparer.OrdinalIgnoreCase)
            {
                [Camera] = Of(("position", KeyTrack.CameraPosition), ("rotation", KeyTrack.CameraRotation),
                    ("zoom", KeyTrack.CameraZoom), ("pivot", KeyTrack.CameraPivot),
                    ("shake", KeyTrack.CameraShake)),
                [Game] = Of(("marker", KeyTrack.Marker), ("checkpoint", KeyTrack.Checkpoint),
                    ("screenLimit", KeyTrack.ScreenLimit), ("background", KeyTrack.Background),
                    ("theme", KeyTrack.Theme)),
                [Player] = Of(("visible", KeyTrack.PlayerVisible), ("control", KeyTrack.PlayerControl),
                    ("collision", KeyTrack.PlayerCollision), ("size", KeyTrack.PlayerSize),
                    ("speed", KeyTrack.PlayerSpeed)),
                [Post] = Of(("bloom", KeyTrack.Bloom), ("chromatic", KeyTrack.Chromatic),
                    ("vignette", KeyTrack.Vignette), ("lens", KeyTrack.Lens), ("grain", KeyTrack.Grain),
                    ("motionBlur", KeyTrack.MotionBlur), ("colorCurves", KeyTrack.ColorCurves),
                    ("liftGammaGain", KeyTrack.LiftGammaGain),
                    ("shadowsMidtonesHighlights", KeyTrack.ShadowsMidtonesHighlights),
                    ("whiteBalance", KeyTrack.WhiteBalance), ("analogGlitch", KeyTrack.AnalogGlitch),
                    ("digitalGlitch", KeyTrack.DigitalGlitch)),
            };

        private static readonly Dictionary<Type, Type> KeyframeTypes = new();

        public static IEnumerable<string> Owners => ByOwner.Keys;

        public static IEnumerable<string> NamesOf(string owner)
            => ByOwner.TryGetValue(owner ?? string.Empty, out var tracks) ? tracks.Keys : Array.Empty<string>();

        public static bool TryParseOwner(string owner, out string canonical)
        {
            canonical = null;
            if (owner == null) return false;

            foreach (var key in ByOwner.Keys)
            {
                if (!string.Equals(key, owner, StringComparison.OrdinalIgnoreCase)) continue;
                canonical = key;
                return true;
            }

            return false;
        }

        public static bool TryParse(string owner, string name, out KeyTrack track)
        {
            track = default;
            return owner != null && name != null && ByOwner.TryGetValue(owner, out var tracks)
                   && tracks.TryGetValue(name, out track);
        }

        /// <summary> The model track behind <paramref name="track"/>. </summary>
        public static EventTracks.EventTrack Get(Level level, KeyTrack track)
            => EventTracks.Get(track, level.Game.Events, level.Game.CameraEvents,
                level.Game.PostProcessingEvents, level.Game.PlayerEvents);

        /// <summary> The most keys the format lets one such track hold. </summary>
        public static int MaxKeys(KeyTrack track) => track switch
        {
            KeyTrack.Marker => LevelRules.MaxMarkerEvents,
            KeyTrack.Checkpoint => LevelRules.MaxCheckpointEvents,
            KeyTrack.ScreenLimit => LevelRules.MaxScreenLimitEvents,
            KeyTrack.Background => LevelRules.MaxBackgroundEvents,
            KeyTrack.Theme => LevelRules.MaxThemeEvents,
            KeyTrack.CameraPosition or KeyTrack.CameraRotation or KeyTrack.CameraZoom
                or KeyTrack.CameraPivot or KeyTrack.CameraShake => LevelRules.MaxCameraKeys,
            KeyTrack.PlayerVisible or KeyTrack.PlayerControl or KeyTrack.PlayerCollision
                or KeyTrack.PlayerSize or KeyTrack.PlayerSpeed => LevelRules.MaxPlayerKeys,
            _ => LevelRules.MaxPostProcessingKeys,
        };

        /// <summary> The key class a track holds, read off the operation that edits it. </summary>
        public static Type KeyframeTypeOf(KeyTrack track)
        {
            var valueOperation = LevelKeyValueOperationTypes.GetValue(track);
            lock (KeyframeTypes)
            {
                if (KeyframeTypes.TryGetValue(valueOperation, out var found)) return found;

                // Markers have no state mirror, so their operations are not the generic base.
                found = valueOperation.BaseType is { IsGenericType: true }
                    ? valueOperation.BaseType.GetGenericArguments()[0]
                    : typeof(Marker);
                KeyframeTypes[valueOperation] = found;
                return found;
            }
        }

        private static Dictionary<string, KeyTrack> Of(params (string Name, KeyTrack Track)[] tracks)
        {
            var result = new Dictionary<string, KeyTrack>(StringComparer.OrdinalIgnoreCase);
            foreach (var (name, track) in tracks) result[name] = track;
            return result;
        }
    }
}
