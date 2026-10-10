using BH.Services.Shared.Steam.Discord;
using UnityEngine;

namespace BH.Specifics.Steam.Discord
{
    // Installed INTO `DiscordPresence` (this assembly exists in Steam builds alone), as
    // SteamWorkshopInstaller does. BeforeSceneLoad because RootScope builds DiscordPresenceService on the
    // first scene. Assigned unconditionally: the reset a disabled domain reload asks for.

    /// <summary> Makes Discord Rich Presence available to the game. </summary>
    public static class DiscordPresenceInstaller
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install()
        {
            DiscordPresence.Initializer = DiscordRuntime.EnsureInitialized;
            DiscordPresence.Sink = DiscordRuntime.Publish;
        }
    }
}
