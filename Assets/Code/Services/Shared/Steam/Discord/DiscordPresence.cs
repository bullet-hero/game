using System;

namespace BH.Services.Shared.Steam.Discord
{
    // HOW `Services.Root` REACHES DISCORD, WHICH IT CANNOT SEE. The Discord Social SDK and the code
    // driving it live in `Specifics.Steam`, compiled only under `BH_BUILD_STEAM`, so the dependency is
    // inverted exactly like `SteamWorkshopSourceProvider`'s: this side owns two delegates whose
    // default is "there is no Discord", and `Specifics.Steam`'s `DiscordPresenceInstaller` fills them
    // on `BeforeSceneLoad`. A build without that assembly never sets them, and `DiscordPresenceService`
    // does not even subscribe to anything there.
    //
    // DISCORD IS STEAM SPECIFICS, not a channel of its own. Unauthenticated Rich Presence talks to a
    // Discord client running on the same PC, and on this project's desktop channels only the Steam
    // builds carry store integrations at all.

    /// <summary> Rich Presence in Discord, in the builds that can show one. </summary>
    public static class DiscordPresence
    {
        /// <summary> Installed by `Specifics.Steam`. Null in every build shipping no Discord. </summary>
        public static Action<ulong> Initializer;

        /// <summary> Installed by `Specifics.Steam`. Takes the presence to show; null clears it. </summary>
        public static Action<DiscordActivityText> Sink;

        /// <summary> Whether this build can show a presence at all. </summary>
        public static bool IsAvailable => Sink != null;

        /// <summary> Brings the Discord client connection up for this application, in the builds that
        /// have one. Does nothing anywhere else, and never throws. </summary>
        public static void EnsureInitialized(ulong applicationId) => Initializer?.Invoke(applicationId);

        /// <summary> Shows <paramref name="text"/> as the player's presence; null clears it. </summary>
        public static void Publish(DiscordActivityText text) => Sink?.Invoke(text);
    }
}
