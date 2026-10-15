using System;
using System.Collections.Generic;
using BH.GamePlayer.Models;
using BH.SDK.Models.Enums.Settings;
using BH.Services.Shared.UI;

namespace BH.Services.Shared.Launch
{
    // Every run option is NULLABLE: "said nothing" differs from "said 3 lives", and only the first is filled
    // from LevelPlayerInfo.Default (what Play does untouched).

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

        // Not a run option: answers the editor, exempt from the blanking on other screens, and never reaches
        // ToPlayerInfo (no field to fill).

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

        /// <summary> `--frame-stats-windows`: also log, per demand window hop, the level frame and the median
        /// CPU-main and GPU time. Implies <see cref="FrameStats"/>. </summary>
        public readonly bool FrameStatsWindows;

        private readonly IReadOnlyList<string> _diagnostics;

        // What was ignored is part of the answer: the host decides where the line goes, not the static
        // parser.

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
            bool? noCollision = null, bool frameStatsWindows = false)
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
            FrameStats = frameStats || frameStatsWindows;
            FrameStatsWindows = frameStatsWindows;
            _diagnostics = diagnostics;
            NoCollision = noCollision;
        }

        // LaunchSource is the CALLER'S: a command-line run is a menu run (records statistics, shipped reflex
        // profile).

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