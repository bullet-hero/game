using System;
using System.Collections.Generic;
using BH.Core.Models.Levels;
using BH.Services.Shared.Build;

namespace BH.Services.Shared.Steam.Discord
{
    /// <summary> Everything the presence is decided from, read off the running game. </summary>
    public readonly struct DiscordPresenceInput
    {
        /// <summary> `ScopeManager.ActiveKey` - `Menu`, `Game`, `Editor` or `Sandbox`. </summary>
        public readonly string ScopeKey;

        /// <summary> A play test started from the level editor (`GameData.IsEditorRoundTrip`). </summary>
        public readonly bool IsEditorRoundTrip;

        /// <summary> Which level source the level came from (`LevelSourceIds`), or null. </summary>
        public readonly string SourceId;

        /// <summary> The level's name in the current language, or null. </summary>
        public readonly string LevelName;

        /// <summary> The level's author names in the current language, or null. </summary>
        public readonly IReadOnlyList<string> AuthorNames;

        /// <summary> Name of the level's folder - a Workshop item's is its published file id. </summary>
        public readonly string LevelDirectoryName;

        /// <summary> Unix seconds the game session started at - the timer never restarts with a screen. </summary>
        public readonly long SessionStartUnixSeconds;

        /// <summary> The build's Steam app id (`BuildSpec.SteamAppId`), for the store button. </summary>
        public readonly uint SteamAppId;

        /// <summary> The community Discord server's invite, or null when the build has none. </summary>
        public readonly string DiscordInviteUrl;

        public DiscordPresenceInput(string scopeKey, bool isEditorRoundTrip, string sourceId, string levelName,
            IReadOnlyList<string> authorNames, string levelDirectoryName, long sessionStartUnixSeconds,
            uint steamAppId, string discordInviteUrl)
        {
            ScopeKey = scopeKey;
            IsEditorRoundTrip = isEditorRoundTrip;
            SourceId = sourceId;
            LevelName = levelName;
            AuthorNames = authorNames;
            LevelDirectoryName = levelDirectoryName;
            SessionStartUnixSeconds = sessionStartUnixSeconds;
            SteamAppId = steamAppId;
            DiscordInviteUrl = discordInviteUrl;
        }
    }

    // WHAT A FRIEND MAY SEE, decided in one place. There is no in-game switch for any of this: user
    // settings are a versioned SDK model, so a bool there is a generation bump, and Discord already
    // owns the off switch (its own activity privacy setting). Privacy is therefore built into WHAT is
    // shown instead:
    //
    // - a level is NAMED only when it is already public - a Workshop item or a level shipped with the
    //   game. A local level may be an unpublished draft, and its name is the author's business;
    // - the editor never names the level being edited, and a play test started from the editor reads
    //   as editing, not as playing;
    // - the menu ignores `GameData.MetaInfo` entirely: the menu's background arena sets it too, and
    //   that is not a level the player is playing.
    //
    // A NAMED LEVEL IS ONE LINE - "Playing: <name> - <authors>" - and splits into details + state only
    // when that line would not fit Discord's limit. `root_discord_playing` is a Smart entry taking the level
    // name as `{0}`, so a translation decides the word order.
    //
    // TWO BUTTONS AT MOST (Discord's limit), so they are ranked: the Steam store page always comes
    // first - it is the one that turns a friend's curiosity into a player - and the second slot is
    // the Workshop item for a Workshop level, the community server otherwise.
    //
    // The limits are Discord's activity object limits; a field over one is rejected by Discord as a
    // whole, so they are enforced here, where they can be tested.

    /// <summary> Turns what the player is doing into the Rich Presence text Discord shows. </summary>
    public static class DiscordPresenceComposer
    {
        /// <summary> Longest details, state or image tooltip Discord accepts. </summary>
        public const int MaxTextLength = 128;

        /// <summary> Shortest text Discord accepts; anything shorter is omitted. </summary>
        public const int MinTextLength = 2;

        /// <summary> Longest button label Discord accepts. </summary>
        public const int MaxButtonLabelLength = 32;

        /// <summary> Longest button url Discord accepts; a longer one drops its button. </summary>
        public const int MaxButtonUrlLength = 512;

        /// <summary> Most buttons one presence carries. </summary>
        public const int MaxButtons = 2;

        /// <summary> Key of the art asset uploaded to the Discord application. </summary>
        public const string LargeImageKey = "logo";

        /// <summary> A Workshop item's public page, missing only its published file id. </summary>
        public const string WorkshopItemUrlPrefix = "https://steamcommunity.com/sharedfiles/filedetails/?id=";

        /// <summary> The game's Steam store page, missing only the app id. </summary>
        public const string SteamStoreUrlPrefix = "https://store.steampowered.com/app/";

        /// <summary> Between the level and its authors on the one-line form. </summary>
        public const string LevelAuthorsSeparator = " - ";

        public const string MenuScope = "Menu";
        public const string GameScope = "Game";
        public const string EditorScope = "Editor";
        public const string SandboxScope = "Sandbox";

        public const string MenuKey = "root_discord_menu";
        public const string EditorKey = "root_discord_editor";
        public const string SandboxKey = "root_discord_sandbox";
        public const string PlayingKey = "root_discord_playing";
        public const string CustomLevelKey = "root_discord_custom-level";
        public const string SteamButtonKey = "root_discord_button-steam";
        public const string WorkshopButtonKey = "root_discord_button-workshop";
        public const string DiscordButtonKey = "root_discord_button-discord";
        public const string GameNameKey = "root_common_game-name";

        private static readonly object[] NoArgs = Array.Empty<object>();

        private const string Ellipsis = "…";
        private const string AuthorSeparator = ", ";

        /// <summary> The presence for <paramref name="input"/>, or null when nothing should be shown
        /// (no screen yet, or one this composer does not know). </summary>
        public static DiscordActivityText Compose(DiscordPresenceInput input, Func<string, object[], string> localize)
        {
            string details;
            string state = null;
            string workshopUrl = null;

            switch (input.ScopeKey)
            {
                case MenuScope:
                    details = localize(MenuKey, NoArgs);
                    break;
                case EditorScope:
                    details = localize(EditorKey, NoArgs);
                    break;
                case SandboxScope:
                    details = localize(SandboxKey, NoArgs);
                    break;
                case GameScope when input.IsEditorRoundTrip:
                    details = localize(EditorKey, NoArgs);
                    break;
                case GameScope when IsPublic(input.SourceId) && !string.IsNullOrWhiteSpace(input.LevelName):
                    (details, state) = LevelLines(localize(PlayingKey, new object[] { input.LevelName.Trim() }),
                        JoinAuthors(input.AuthorNames));
                    if (input.SourceId == LevelSourceIds.Workshop
                        && ulong.TryParse(input.LevelDirectoryName, out var itemId) && itemId != 0)
                        workshopUrl = WorkshopItemUrlPrefix + itemId;
                    break;
                case GameScope:
                    details = localize(CustomLevelKey, NoArgs);
                    break;
                default:
                    return null;
            }

            var buttons = new List<DiscordButton>(MaxButtons);
            if (input.SteamAppId != BuildSpec.NoSteamAppId)
                AddButton(buttons, localize(SteamButtonKey, NoArgs), SteamStoreUrlPrefix + input.SteamAppId);
            if (workshopUrl != null)
                AddButton(buttons, localize(WorkshopButtonKey, NoArgs), workshopUrl);
            if (!string.IsNullOrWhiteSpace(input.DiscordInviteUrl))
                AddButton(buttons, localize(DiscordButtonKey, NoArgs), input.DiscordInviteUrl);

            return new DiscordActivityText(
                Clamp(details, MaxTextLength),
                Clamp(state, MaxTextLength),
                LargeImageKey,
                Clamp(localize(GameNameKey, NoArgs), MaxTextLength),
                input.SessionStartUnixSeconds,
                buttons);
        }

        /// <summary> <paramref name="text"/> trimmed and cut to <paramref name="maxLength"/> (ending in
        /// an ellipsis when cut), or null when it is shorter than <see cref="MinTextLength"/>. </summary>
        public static string Clamp(string text, int maxLength)
        {
            if (text == null) return null;

            text = text.Trim();
            if (text.Length < MinTextLength) return null;
            if (text.Length <= maxLength) return text;

            return text.Substring(0, maxLength - Ellipsis.Length).TrimEnd() + Ellipsis;
        }

        // One line when it fits, details + state when it does not: the authors move to the second line
        // whole rather than being cut mid-name on the first.
        private static (string details, string state) LevelLines(string playing, string authors)
        {
            if (authors == null) return (playing, null);

            var oneLine = playing + LevelAuthorsSeparator + authors;
            return oneLine.Length <= MaxTextLength ? (oneLine, null) : (playing, authors);
        }

        private static bool IsPublic(string sourceId)
            => sourceId == LevelSourceIds.Workshop || sourceId == LevelSourceIds.Builtin;

        private static string JoinAuthors(IReadOnlyList<string> names)
        {
            if (names == null || names.Count == 0) return null;

            var kept = new List<string>(names.Count);
            foreach (var name in names)
                if (!string.IsNullOrWhiteSpace(name))
                    kept.Add(name.Trim());

            return kept.Count == 0 ? null : string.Join(AuthorSeparator, kept);
        }

        private static void AddButton(List<DiscordButton> buttons, string label, string url)
        {
            if (buttons.Count >= MaxButtons || url.Length > MaxButtonUrlLength) return;

            label = Clamp(label, MaxButtonLabelLength);
            if (label == null) return;

            buttons.Add(new DiscordButton(label, url));
        }
    }
}