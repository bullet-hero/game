using System.Linq;
using BH.Core.Models.Levels;
using BH.Services.Shared.Steam.Discord;
using NUnit.Framework;

namespace BH.Services.Shared.Tests
{
    // What a Discord friend sees is decided by the composer alone, so the privacy rules are pinned
    // here: only an already-public level is named, the editor never is, and every field stays inside
    // Discord's limits (a field over one makes Discord reject the whole presence).

    /// <summary> The Rich Presence text composed from what the player is doing. </summary>
    public class DiscordPresenceComposerTests
    {
        private const string Invite = "https://discord.gg/example";
        private const long Started = 1_700_000_000;
        private const uint AppId = 4546060;

        // "[key]", or "[key:arg]" for an entry taking the level name - the way Smart substitution
        // would read with the real table.
        private static string Localize(string key, object[] args)
            => args.Length == 0 ? "[" + key + "]" : "[" + key + ":" + args[0] + "]";

        private static DiscordPresenceInput Input(string scope, string source = null, string name = null,
            string[] authors = null, string folder = null, bool roundTrip = false, string invite = Invite,
            uint appId = AppId)
            => new(scope, roundTrip, source, name, authors, folder, Started, appId, invite);

        private static DiscordActivityText Compose(DiscordPresenceInput input)
            => DiscordPresenceComposer.Compose(input, Localize);

        private static string[] Labels(DiscordActivityText text) => text.Buttons.Select(b => b.Label).ToArray();

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Menu_ShowsMenu()
        {
            var text = Compose(Input(DiscordPresenceComposer.MenuScope, LevelSourceIds.Workshop, "Arena bot level"));

            Assert.That(text.Details, Is.EqualTo("[root_discord_menu]"), "The background arena is not played.");
            Assert.That(text.State, Is.Null);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Editor_NeverNamesTheLevel()
        {
            var text = Compose(Input(DiscordPresenceComposer.EditorScope, LevelSourceIds.Workshop, "Secret"));

            Assert.That(text.Details, Is.EqualTo("[root_discord_editor]"));
            Assert.That(text.State, Is.Null);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Sandbox_ShowsSandbox()
            => Assert.That(Compose(Input(DiscordPresenceComposer.SandboxScope)).Details,
                Is.EqualTo("[root_discord_sandbox]"));

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void EditorRoundTrip_ReadsAsEditing()
            => Assert.That(Compose(Input(DiscordPresenceComposer.GameScope, LevelSourceIds.Workshop, "Draft",
                roundTrip: true)).Details, Is.EqualTo("[root_discord_editor]"));

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void WorkshopLevel_IsOneLineWithAuthors_AndSteamThenWorkshopButtons()
        {
            var text = Compose(Input(DiscordPresenceComposer.GameScope, LevelSourceIds.Workshop, "Neon Rain",
                new[] { "vertoker", " guest " }, "3456789012"));

            Assert.That(text.Details, Is.EqualTo("[root_discord_playing:Neon Rain] - vertoker, guest"));
            Assert.That(text.State, Is.Null);
            Assert.That(Labels(text), Is.EqualTo(new[]
                { "[root_discord_button-steam]", "[root_discord_button-workshop]" }));
            Assert.That(text.Buttons[0].Url, Is.EqualTo(DiscordPresenceComposer.SteamStoreUrlPrefix + AppId));
            Assert.That(text.Buttons[1].Url, Is.EqualTo(DiscordPresenceComposer.WorkshopItemUrlPrefix + "3456789012"));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void LevelWithoutAuthors_IsJustThePlayingLine()
            => Assert.That(Compose(Input(DiscordPresenceComposer.GameScope, LevelSourceIds.Builtin, "Tutorial One"))
                .Details, Is.EqualTo("[root_discord_playing:Tutorial One]"));

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TooLongForOneLine_MovesAuthorsToTheSecondLine()
        {
            var authors = new[] { new string('a', 60), new string('b', 60) };
            var text = Compose(Input(DiscordPresenceComposer.GameScope, LevelSourceIds.Workshop, "Neon Rain", authors));

            Assert.That(text.Details, Is.EqualTo("[root_discord_playing:Neon Rain]"));
            Assert.That(text.State, Is.EqualTo(authors[0] + ", " + authors[1]));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void BuiltinLevel_IsNamed_WithSteamThenDiscordButtons()
        {
            var text = Compose(Input(DiscordPresenceComposer.GameScope, LevelSourceIds.Builtin, "Tutorial One",
                folder: "123"));

            Assert.That(text.Details, Is.EqualTo("[root_discord_playing:Tutorial One]"));
            Assert.That(Labels(text), Is.EqualTo(new[]
                { "[root_discord_button-steam]", "[root_discord_button-discord]" }));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void LocalLevel_IsNotNamed()
        {
            var text = Compose(Input(DiscordPresenceComposer.GameScope, LevelSourceIds.Local, "My draft",
                new[] { "me" }));

            Assert.That(text.Details, Is.EqualTo("[root_discord_custom-level]"));
            Assert.That(text.State, Is.Null);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void WorkshopLevel_NonNumericFolder_FallsBackToDiscordButton()
            => Assert.That(Labels(Compose(Input(DiscordPresenceComposer.GameScope, LevelSourceIds.Workshop,
                "Neon Rain", folder: "neon-rain"))), Is.EqualTo(new[]
                { "[root_discord_button-steam]", "[root_discord_button-discord]" }));

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void NoSteamApp_NoInvite_HasNoButtons()
            => Assert.That(Compose(Input(DiscordPresenceComposer.MenuScope, invite: "", appId: 0)).Buttons,
                Is.Empty);

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Timer_IsTheSessionStart_OnEveryScreen()
        {
            Assert.That(Compose(Input(DiscordPresenceComposer.MenuScope)).StartUnixSeconds, Is.EqualTo(Started));
            Assert.That(Compose(Input(DiscordPresenceComposer.EditorScope)).StartUnixSeconds, Is.EqualTo(Started));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void UnknownScope_ClearsThePresence()
        {
            Assert.That(Compose(Input(null)), Is.Null);
            Assert.That(Compose(Input("Elsewhere")), Is.Null);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void LongName_IsCutWithEllipsis()
        {
            var text = Compose(Input(DiscordPresenceComposer.GameScope, LevelSourceIds.Workshop, new string('a', 200)));

            Assert.That(text.Details.Length, Is.EqualTo(DiscordPresenceComposer.MaxTextLength));
            Assert.That(text.Details, Does.EndWith("…"));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void LongButtonLabel_IsCut()
        {
            var text = DiscordPresenceComposer.Compose(Input(DiscordPresenceComposer.MenuScope),
                (key, _) => key == DiscordPresenceComposer.SteamButtonKey ? new string('b', 50) : key);

            Assert.That(text.Buttons[0].Label.Length, Is.EqualTo(DiscordPresenceComposer.MaxButtonLabelLength));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void EqualInputs_ComposeEqualText()
        {
            var input = Input(DiscordPresenceComposer.GameScope, LevelSourceIds.Workshop, "Neon Rain",
                new[] { "vertoker" }, "42");

            Assert.That(Compose(input), Is.EqualTo(Compose(input)));
            Assert.That(Compose(input).GetHashCode(), Is.EqualTo(Compose(input).GetHashCode()));
            Assert.That(Compose(input), Is.Not.EqualTo(Compose(Input(DiscordPresenceComposer.MenuScope))));
        }
    }
}