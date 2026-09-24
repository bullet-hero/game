using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using BH.SDK.Models.Enums.Settings;
using BH.SDK.Rules;
using BH.Services.Shared.UI;
using BH.Shared.Utils;

namespace BH.Services.Shared.Launch
{
    // THE DIAGNOSTICS BELOW ARE LOG-ONLY AND STAY ENGLISH. A launch argument is typed by whoever
    // starts the process - a developer, a store's launch options, a test harness - and what it says
    // back about a malformed one belongs in the same language as the argument itself.

    // WE OWN `--` AND NOTHING ELSE. Unity's own switches are single-dashed (`-screen-width`,
    // `-batchmode`, `-force-vulkan`) and a launcher appends bare tokens of its own, starting with
    // the path of the executable; every one of those arrives on a perfectly ordinary launch. So a
    // token that is not ours is skipped in SILENCE - reporting them would fill the log on exactly
    // the builds a player actually runs - while an unrecognized `--` token IS reported, because
    // there is nobody else it could have been meant for.
    //
    // NOTHING HERE CAN STOP THE BOOT. Every refusal leaves the game launching normally with that
    // one argument dropped, which is the same discipline KeybindingsService keeps for a key name
    // nothing recognizes. A command line is typed by hand, pasted from a forum, or written into a
    // Steam launch option years ago and forgotten; a game that refuses to start over one of them is
    // a game the player cannot fix without the very screen it is refusing to open.

    /// <summary> Reads the game's own command-line arguments. </summary>
    public static class LaunchArgsParser
    {
        private const string Prefix = "--";

        // The level screen's own slider, which is where a player picks this number by hand
        // (LevelView.uxml, `life-slider`). A command line may not reach past what that control can
        // express, so the bound is restated here rather than left open.

        /// <summary> Highest `--lives` the level screen can also produce. </summary>
        public const int MaxLifeCount = 16;

        /// <summary> Turns one typed line into tokens, keeping a quoted value whole. </summary>
        public static string[] Split(string line)
        {
            if (string.IsNullOrWhiteSpace(line)) return Array.Empty<string>();

            var tokens = new List<string>();
            var current = new StringBuilder();
            var quoted = false;
            var started = false;

            foreach (var c in line)
            {
                if (c == '"')
                {
                    // An empty pair of quotes is still a token - it is how a value is deliberately
                    // blanked - so the flag survives the character that produced nothing.
                    quoted = !quoted;
                    started = true;
                    continue;
                }

                if (!quoted && char.IsWhiteSpace(c))
                {
                    if (started) tokens.Add(current.ToString());
                    current.Clear();
                    started = false;
                    continue;
                }

                current.Append(c);
                started = true;
            }

            if (started) tokens.Add(current.ToString());

            return tokens.ToArray();
        }

        /// <summary> Reads the tokens the OS handed the process. </summary>
        public static LaunchArgs Parse(IReadOnlyList<string> tokens)
        {
            var diagnostics = new List<string>();

            var screen = LaunchScreen.NotSpecified;
            var screenSet = false;
            var screenConflict = false;

            string level = null;
            SettingsTab? tab = null;
            bool? checkpoints = null;
            BotKind? bot = null;
            int? lives = null;
            float? speed = null;
            int? seed = null;
            bool? autosave = null;
            var suppressGameSaves = false;
            LaunchCameraPath? cameraPath = null;
            var frameStats = false;

            for (var i = 0; i < (tokens?.Count ?? 0); i++)
            {
                // ReSharper disable once PossibleNullReferenceException
                var token = tokens[i];
                if (string.IsNullOrEmpty(token) || !token.StartsWith(Prefix, StringComparison.Ordinal))
                    continue;

                var body = token.Substring(Prefix.Length);
                string inline = null;

                var equals = body.IndexOf('=');
                if (equals >= 0)
                {
                    inline = body.Substring(equals + 1);
                    body = body.Substring(0, equals);
                }

                var key = body.ToLowerInvariant();

                switch (key)
                {
                    case "menu":
                        SetScreen(LaunchScreen.Menu);
                        break;
                    case "editor":
                        SetScreen(LaunchScreen.Editor);
                        break;
                    case "game":
                        SetScreen(LaunchScreen.Game);
                        break;
                    case "settings":
                        SetScreen(LaunchScreen.Settings);
                        if (TakeOptionalValue(inline, ref i, out var tabText))
                            tab = ReadSettingsTab(token, tabText);
                        break;

                    case "checkpoints":
                        checkpoints = true;
                        break;
                    case "no-checkpoints":
                        checkpoints = false;
                        break;

                    case "level":
                        if (TakeValue(token, inline, ref i, out var target)) level = target;
                        break;

                    case "speed":
                        if (TakeValue(token, inline, ref i, out var speedText))
                            speed = ReadSpeed(token, speedText);
                        break;

                    case "lives":
                        if (TakeValue(token, inline, ref i, out var livesText))
                            lives = ReadLives(token, livesText);
                        break;

                    case "seed":
                        if (TakeValue(token, inline, ref i, out var seedText))
                            seed = ReadSeed(token, seedText);
                        break;

                    case "bot":
                        if (TakeValue(token, inline, ref i, out var botText))
                            bot = ReadBot(token, botText);
                        break;

                    // A VALUE RATHER THAN THE FLAG PAIR `--checkpoints` / `--no-checkpoints` USES,
                    // and the difference is what the argument overrides. A run option overrides a
                    // control on the screen in front of the player, so naming it at all means
                    // turning it on; autosave overrides a SAVED setting the player cannot see from
                    // the command line, and forcing it back on for one launch is as ordinary a
                    // request as forcing it off.
                    case "autosave":
                        if (TakeValue(token, inline, ref i, out var autosaveText))
                            autosave = ReadAutosave(token, autosaveText);
                        break;

                    // A FLAG, NOT A VALUE, and the opposite of autosave's reasoning: there is no
                    // "force it off" for one launch, since off is what every launch without it is.
                    case "suppress-game-saves":
                        suppressGameSaves = true;
                        break;

                    // Measuring switches - see LaunchArgs. Exempt from the run-option blanking.
                    case "camera-path":
                        if (TakeValue(token, inline, ref i, out var pathText))
                            cameraPath = ReadCameraPath(token, pathText);
                        break;
                    case "frame-stats":
                        frameStats = true;
                        break;

                    default:
                        diagnostics.Add($"unknown argument '{token}' was ignored");
                        break;
                }
            }

            // RESOLVED AFTER THE WHOLE LINE, because both of these are properties of the line rather
            // than of a token: which flag came second cannot decide a conflict, and `--game` is only
            // wrong once it is known that no `--level` follows it.
            if (screenConflict)
            {
                diagnostics.Add("more than one screen was asked for; opening the usual one instead");
                screen = LaunchScreen.NotSpecified;
            }

            if (screen == LaunchScreen.Game && level == null)
            {
                diagnostics.Add("'--game' names no level to play; opening the usual screen instead");
                screen = LaunchScreen.NotSpecified;
            }

            // A run option is an answer to the launch `--game` performs. Applying one to a launch
            // the player is still standing in front of would silently overwrite a control they can
            // see, which is worse than doing nothing and saying so.
            if (screen != LaunchScreen.Game &&
                (checkpoints.HasValue || bot.HasValue || lives.HasValue || speed.HasValue || seed.HasValue))
            {
                diagnostics.Add("run options apply to '--game' only and were ignored");
                checkpoints = null;
                bot = null;
                lives = null;
                speed = null;
                seed = null;
            }

            // The only way to name a tab and not end on the settings screen is the conflict above,
            // which has already said so. A second line about the tab would describe the same typo
            // twice.
            if (screen != LaunchScreen.Settings) tab = null;

            return new LaunchArgs(screen, level, tab, checkpoints, bot, lives, speed, seed, autosave,
                suppressGameSaves, cameraPath, frameStats, diagnostics);

            void SetScreen(LaunchScreen value)
            {
                // The same flag twice is one opinion stated twice, not a conflict.
                if (screenSet && screen != value) screenConflict = true;

                screen = value;
                screenSet = true;
            }

            bool TakeValue(string flag, string inlineValue, ref int index, out string value)
            {
                if (inlineValue != null)
                {
                    value = inlineValue.Trim();
                    if (value.Length != 0) return true;

                    diagnostics.Add($"'{flag}' was given no value and was ignored");
                    return false;
                }

                // The NEXT token is only a value if it is not an argument itself. Eating one would
                // silently drop the flag the player did type - `--level --editor` opening nothing.
                var next = index + 1;
                if (next < tokens.Count && !string.IsNullOrEmpty(tokens[next]) &&
                    !tokens[next].StartsWith(Prefix, StringComparison.Ordinal))
                {
                    index = next;
                    value = tokens[next].Trim();
                    if (value.Length != 0) return true;
                }

                diagnostics.Add($"'{flag}' was given no value and was ignored");
                value = null;
                return false;
            }

            // `--settings` NAMES A TAB OR NOTHING, which is why it cannot go through TakeValue: that
            // one reports a flag left without a value, and a bare `--settings` is a complete request
            // rather than half of one. So an absent value is SILENCE here, and only a value nothing
            // recognizes is reported. The index moves only once a token has actually been taken.
            bool TakeOptionalValue(string inlineValue, ref int index, out string value)
            {
                if (inlineValue != null)
                {
                    value = inlineValue.Trim();
                    return value.Length != 0;
                }

                var next = index + 1;
                if (next < tokens.Count && !string.IsNullOrEmpty(tokens[next]) &&
                    !tokens[next].StartsWith(Prefix, StringComparison.Ordinal))
                {
                    value = tokens[next].Trim();
                    if (value.Length != 0)
                    {
                        index = next;
                        return true;
                    }
                }

                value = null;
                return false;
            }

            SettingsTab? ReadSettingsTab(string flag, string text)
            {
                if (SettingsTabs.TryParse(text, out var value)) return value;

                diagnostics.Add($"'{flag} {text}' names no settings tab ({SettingsTabs.List}) and was ignored");
                return null;
            }

            // EVERY NUMBER IS READ INVARIANT OF THE CULTURE. A command line is the same text on
            // every machine, and reading `1.5` under the current one makes it a parse failure on a
            // Russian or German system and nowhere else.

            float? ReadSpeed(string flag, string text)
            {
                if (float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value)
                    && value > 0f && value <= FrameRules.MaxSpeed)
                    return FrameUtils.FormatSpeed(value);

                diagnostics.Add($"'{flag} {text}' is not a speed in (0, {FrameRules.MaxSpeed}] and was ignored");
                return null;
            }

            int? ReadLives(string flag, string text)
            {
                // Zero is the immortality option, not an empty answer.
                if (int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)
                    && value >= 0 && value <= MaxLifeCount)
                    return value;

                diagnostics.Add($"'{flag} {text}' is not a life count in [0, {MaxLifeCount}] and was ignored");
                return null;
            }

            int? ReadSeed(string flag, string text)
            {
                // LevelRules.NullSeed (0) is legal here: it is what "leave this run unseeded" is
                // spelled as everywhere else, so refusing it would make the field unwritable.
                if (int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)
                    && LevelRules.IsSeedInput(value))
                    return value;

                diagnostics.Add($"'{flag} {text}' is not a seed and was ignored");
                return null;
            }

            bool? ReadAutosave(string flag, string text)
            {
                switch (text.ToLowerInvariant())
                {
                    case "on": return true;
                    case "off": return false;
                }

                diagnostics.Add($"'{flag} {text}' is not 'on' or 'off' and was ignored");
                return null;
            }

            LaunchCameraPath? ReadCameraPath(string flag, string text)
            {
                switch (text.ToLowerInvariant())
                {
                    case "offscreen": return LaunchCameraPath.Offscreen;
                    case "direct": return LaunchCameraPath.Direct;
                    case "lean": return LaunchCameraPath.Lean;
                    case "memoryless": return LaunchCameraPath.Memoryless;
                }

                diagnostics.Add($"'{flag} {text}' names no camera path (offscreen, direct, lean, memoryless) " +
                                "and was ignored");
                return null;
            }

            BotKind? ReadBot(string flag, string text)
            {
                switch (text.ToLowerInvariant())
                {
                    case "none": return BotKind.None;
                    case "reflex": return BotKind.Reflex;
                    case "warm": return BotKind.Warm;
                }

                diagnostics.Add($"'{flag} {text}' names no bot (none, reflex, warm) and was ignored");
                return null;
            }
        }
    }
}