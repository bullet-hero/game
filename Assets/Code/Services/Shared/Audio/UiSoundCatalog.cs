using System.Collections.Generic;
using BH.SDK.Models.Primitives.Resources;

namespace BH.Services.Shared.Audio
{
    // The ids are the game's own audio presets (kenney_interface-sounds 1-100, kenney_ui-audio 101-121), CC0.
    // Only dry, short clicks and ticks are used; hover ships Null (the router no longer listens for it).
    // An id is frozen by Core.Tests' GamePresetCatalog: add a role by picking an id, never by renumbering.

    /// <summary> The one mapping from an interface role to the clip that plays it. </summary>
    public static class UiSoundCatalog
    {
        /// <summary> Lowest preset id this may name - below it lies Null and the user range. </summary>
        public const int MinPresetValue = AudioResourceId.MinGameDefinedValue;

        /// <summary> Highest preset id the game currently ships. </summary>
        public const int MaxPresetValue = 121;

        private static readonly Dictionary<UiSound, UiSoundEntry> Map = new()
        {
            // The ordinary press, and the one everything else is balanced against.
            { UiSound.Click, new UiSoundEntry(7, 1f) }, // click_002

            // Silent by decision - see the header.
            { UiSound.Hover, UiSoundEntry.Silent },

            // Leaving is quieter than arriving: a tick under a click.
            { UiSound.Back, new UiSoundEntry(95, 0.85f) }, // tick_002
            { UiSound.Switch, new UiSoundEntry(9, 1f) }, // click_004
            { UiSound.Select, new UiSoundEntry(79, 0.9f) }, // select_001

            // Glass carries much further than a click at the same nominal level, which is what the
            // gain is for. Confirm is the same clip as Close and deliberately louder: it reports
            // work that finished rather than a window going away.
            { UiSound.Open, new UiSoundEntry(35, 0.6f) }, // glass_005
            { UiSound.Close, new UiSoundEntry(36, 0.6f) }, // glass_006
            { UiSound.Confirm, new UiSoundEntry(36, 0.75f) }, // glass_006

            { UiSound.Error, new UiSoundEntry(23, 0.8f) }, // error_001

            // The quietest thing in the set, because it is the one that repeats: undo and redo are
            // pressed in bursts.
            { UiSound.Tick, new UiSoundEntry(40, 0.5f) }, // glitch_004

            { UiSound.Drop, new UiSoundEntry(19, 0.9f) } // drop_001
        };

        /// <summary> Every role this catalog answers, for whoever needs to walk them. </summary>
        public static IReadOnlyDictionary<UiSound, UiSoundEntry> All => Map;

        /// <summary> The clip and level a role plays at, or a silent entry when it plays nothing.
        /// </summary>
        public static UiSoundEntry Resolve(UiSound sound) =>
            Map.TryGetValue(sound, out var entry) ? entry : UiSoundEntry.Silent;
    }
}