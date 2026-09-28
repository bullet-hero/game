using System;
using System.Collections.Generic;
using BH.GamePlayer.Models;
using BH.SDK.Models.Enums.Settings;
using BH.Services.Shared.UI;

namespace BH.Services.Shared.Launch
{
    // EVERY RUN OPTION IS NULLABLE, and that is what keeps this struct from having to know what a
    // default launch looks like. "The player said nothing" and "the player said 3 lives" are
    // different facts, and only the first may be filled in from LevelPlayerInfo.Default - which is
    // the level screen's own answer, so a command line that omits an option gets exactly what
    // pressing Play without touching anything gets.

    /// <summary> What the command line asked for, already validated. </summary>
    public readonly struct LaunchArgs
    {
        /// <summary> Which screen to open. </summary>
        public readonly LaunchScreen Screen;

        /// <summary> The level `--level` named: a LevelId or a folder, verbatim. Null when absent. </summary>
        public readonly string LevelTarget;

        /// <summary> The settings page `--settings` named, or null for the one the screen was last
        /// left on. </summary>
        public readonly SettingsTab? Tab;

        /// <summary> Run checkpoints, or null for the default. </summary>
        public readonly bool? UseCheckpoints;

        /// <summary> Which bot plays, or null for the default. </summary>
        public readonly BotKind? Bot;

        /// <summary> Lives, or null for the default. </summary>
        public readonly int? LifeCount;

        /// <summary> Playback speed, or null for the default. </summary>
        public readonly float? Speed;

        /// <summary> Seed this launch pins, or null for the default. </summary>
        public readonly int? Seed;

        /// <summary> `--no-collision`: the avatar collides with nothing. Null for the default. </summary>
        public readonly bool? NoCollision;

        // NOT A RUN OPTION, and it is the first thing here that is not. The others answer the launch
        // `--game` performs and are blanked on any other screen; this one answers the editor, whose
        // autosave is a user setting rather than anything a launch screen shows. So it is exempt
        // from that blanking rule and it never reaches ToPlayerInfo - LevelPlayerInfo has no field
        // it could fill.

        /// <summary> Force the editor's autosave on or off, or null to obey the user's setting. </summary>
        public readonly bool? Autosave;

        /// <summary> `--suppress-game-saves`: the game writes none of its own saves this launch, and
        /// nothing in the game can turn that off. Exempt from the run-option blanking, like
        /// <see cref="Autosave"/>, and never written back to settings. </summary>
        public readonly bool SuppressGameSaves;

        // A MEASURING SWITCH, exempt from the run-option blanking like the two above: it answers the
        // process rather than the launch `--game` performs, and a comparison is made by opening the
        // same level from the editor and from the game in one session.

        /// <summary> `--frame-stats`: log a frame-time summary per screen and per top view. </summary>
        public readonly bool FrameStats;

        private readonly IReadOnlyList<string> _diagnostics;

        // WHAT WAS IGNORED IS PART OF THE ANSWER, not a side effect logged inside the parser. A
        // player who mistyped an argument sees a game that launched normally and did nothing they
        // asked for; the only thing that can tell them why is a line naming the argument, and the
        // only thing that can decide where such a line goes is the host, not a static parser.

        /// <summary> One line per argument that was refused or ignored. Never null. </summary>
        public IReadOnlyList<string> Diagnostics => _diagnostics ?? Array.Empty<string>();

        /// <summary> Whether a level was named. </summary>
        public bool HasLevelTarget => !string.IsNullOrEmpty(LevelTarget);

        /// <summary> Whether the named level should start playing without stopping on its screen. </summary>
        public bool AutoPlay => Screen == LaunchScreen.Game && HasLevelTarget;

        /// <summary> An empty command line. </summary>
        public static LaunchArgs None => default;

        public LaunchArgs(LaunchScreen screen, string levelTarget, SettingsTab? tab, bool? useCheckpoints,
            BotKind? bot, int? lifeCount, float? speed, int? seed, bool? autosave,
            bool suppressGameSaves, bool frameStats, IReadOnlyList<string> diagnostics,
            bool? noCollision = null)
        {
            Screen = screen;
            LevelTarget = levelTarget;
            Tab = tab;
            UseCheckpoints = useCheckpoints;
            Bot = bot;
            LifeCount = lifeCount;
            Speed = speed;
            Seed = seed;
            Autosave = autosave;
            SuppressGameSaves = suppressGameSaves;
            FrameStats = frameStats;
            _diagnostics = diagnostics;
            NoCollision = noCollision;
        }

        // LaunchSource is the CALLER'S, because it describes where the launch came from in the
        // game's own terms - and a command line is not one of them. A run started this way is a
        // menu run: it records statistics, it resolves the shipped reflex profile, and it compares
        // against every other run the player has made. Being able to start it without clicking is
        // not a different kind of run.

        /// <summary> The launch these arguments describe, with every absent option filled in from
        /// <see cref="LevelPlayerInfo.Default"/>. </summary>
        public LevelPlayerInfo ToPlayerInfo(LaunchSource source)
        {
            var fallback = LevelPlayerInfo.Default;

            return new LevelPlayerInfo(
                UseCheckpoints ?? fallback.UseCheckpoints,
                Bot ?? fallback.Bot,
                LifeCount ?? fallback.LifeCount,
                Speed ?? fallback.Speed,
                Seed ?? fallback.Seed,
                source,
                NoCollision ?? fallback.NoCollision);
        }
    }
}