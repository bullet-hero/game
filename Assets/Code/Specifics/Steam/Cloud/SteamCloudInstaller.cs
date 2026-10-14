using BH.Services.Shared.Cloud;
using UnityEngine;

namespace BH.Specifics.Steam.Cloud
{
    // Installs Steam Cloud into Services.Shared's seam. Docs/Architecture/SPECIFICS_LAYER.md

    internal static class SteamCloudInstaller
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetForSession() => CloudStoreProvider.Store = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install() => CloudStoreProvider.Store = new SteamCloudStore();
    }
}
