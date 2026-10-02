using BH.Services.Shared.Steam.Discord;
using UnityEngine;

namespace BH.Specifics.Steam.Discord
{
    // THE DISCORD HALF OF `DiscordPresence`, installed into it rather than called from it - the same
    // arrangement as `SteamWorkshopInstaller`, for the same reason: this assembly exists in the Steam
    // builds alone, so it is the one that reaches up. `BeforeSceneLoad` because `RootScope` builds
    // `DiscordPresenceService` on the first scene, and the service checks the seam in `Initialize`.
    // Assigned unconditionally, which is the reset a disabled domain reload asks for.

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
