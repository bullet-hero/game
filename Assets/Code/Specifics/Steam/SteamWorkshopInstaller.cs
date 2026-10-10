using BH.Services.Shared.Steam;
using UnityEngine;

namespace BH.Specifics.Steam
{
    // Installed INTO `SteamWorkshopSourceProvider` (this assembly exists in Steam builds alone).
    // BeforeSceneLoad is the latest hook ahead of RootScope. It initializes nothing: that needs
    // BuildSpec.SteamAppId, which arrives with the scene.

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