using System.Collections.Generic;
using BH.SDK.Models.Primitives.Resources;

namespace BH.Services.Shared.Audio
{
    // WHICH CLIP SAYS WHAT, AND HOW LOUD. The ids are the game's own audio presets - the two Kenney
    // sets already shipped as AudioResourceScriptables (1-100 kenney_interface-sounds, 101-121
    // kenney_ui-audio), reachable through GameResources.AudioPresets. So the interface costs no
    // additional bytes in a build and no additional licensing: both sets are CC0 and already
    // described in Assets/Settings/Licensing.
    //
    // THE SELECTION IS DRY AND SHORT ON PURPOSE. Everything named here is a click, a tick, a short
    // glass or one glitch; the sweeping and musical families in the same library (bong, pluck,
    // question, scratch, scroll, and the nine-strong maximize/minimize sweeps) are deliberately
    // unused. They are not worse sounds - they are sounds with a character, and a character is
    // exactly what an interface sound must not have here.
    //
    // A ROLE MAY BE SILENT, AND HOVER IS - TWICE OVER NOW. A pointer crossing a button is the most
    // frequent event the interface can possibly react to, and reacting to it was the first thing
    // that became tiring in practice. It carries Null here, and UiSoundRouter no longer listens for
    // the pointer at all: a role whose clip is the only thing stopping it still costs a control
    // resolve per mouse move, and still reads as one table cell away from coming back. The entry
    // stays as the record of the decision, and as what Resolve answers if anything ever asks.
    //
    // AN ID IS A NUMBER A LEVEL FILE CAN ALSO CONTAIN, and that is safe rather than lucky:
    // AudioResourceScriptable has no setter and Core.Tests' GamePresetCatalog is the frozen record
    // every one of the 121 is checked against, so an id cannot shift under this table. Adding a
    // role means picking an id out of that frozen list, never renumbering anything.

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