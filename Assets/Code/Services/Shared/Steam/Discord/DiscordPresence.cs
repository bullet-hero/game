using System;

namespace BH.Services.Shared.Steam.Discord
{
    // Inverted like `SteamWorkshopSourceProvider`: two delegates whose default is "there is no Discord",
    // filled by `Specifics.Steam`'s DiscordPresenceInstaller. Discord is Steam specifics, not a channel.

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
