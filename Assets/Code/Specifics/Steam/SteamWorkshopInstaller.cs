using BH.Services.Shared.Steam;
using UnityEngine;

namespace BH.Specifics.Steam
{
    // THE STEAM HALF OF `SteamWorkshopSourceProvider`, installed into it rather than called from it.
    // This assembly compiles only under `BH_BUILD_STEAM`, so it is the one that must reach UP: the
    // provider in `Services.Shared` cannot name a type that does not exist in eleven of the twelve
    // builds, while this can name anything it likes. `BuildSpecResolver`/`BuildSpecEditorResolver`
    // is the same arrangement between that assembly and `Services.Editor`.
    //
    // `BeforeSceneLoad` because `RootScope` reads the provider while it builds the container, which
    // is `Awake` on the first scene - the latest hook that still runs before it. `SteamRuntime`'s own
    // reset runs earlier still, on `SubsystemRegistration`.
    //
    // IT CONSTRUCTS NOTHING AND INITIALIZES NOTHING HERE, and that is a limit rather than a policy:
    // bringing the client up needs BuildSpec.SteamAppId, and the spec arrives with the scene. So
    // this installs BOTH delegates and RootScope calls the second one the moment it has resolved the
    // spec - see SteamWorkshopSourceProvider.EnsureInitialized for why that moment matters.

    /// <summary> Makes the Steam workshop available as a level and collection source, and as a place to publish. </summary>
    public static class SteamWorkshopInstaller
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install()
        {
            SteamWorkshopSourceProvider.Provider = Create;
            SteamWorkshopSourceProvider.CollectionProvider = (id, appId, settings)
                => new SteamWorkshopCollectionSource(id, appId, settings);
            SteamWorkshopSourceProvider.Initializer = appId => SteamRuntime.EnsureInitialized(appId);
            SteamWorkshopPublisher.Publisher = SteamWorkshopPublisherImpl.PublishAsync;
            SteamWorkshopPublisher.OpenItemPage = SteamWorkshopPublisherImpl.OpenItemPage;
        }

        private static Core.Models.Levels.ILevelSource Create(string id, uint appId,
            BH.SDK.Models.SettingGroups.GeneralSettings settings)
            => new SteamWorkshopLevelSource(id, appId, settings);
    }
}