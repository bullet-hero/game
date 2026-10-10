using BH.Services.Shared.Storage;
using UnityEngine;

namespace BH.Specifics.Android
{
    // Installed INTO `NativeStorageProvider` (Services cannot name this assembly), like
    // SteamWorkshopInstaller; BeforeSceneLoad is ahead of RootScope. SubsystemRegistration is load-bearing: a
    // stale static points at a destroyed SafCallbackHelper and every picker after the first hangs.

    /// <summary> Installs Android storage into the seam `Services` owns. </summary>
    internal static class AndroidStorageInstaller
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetForSession()
        {
            NativeStorageProvider.Native = null;
            SafCallbackHelper.ResetForSession();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install()
            => NativeStorageProvider.Native = new AndroidNativeStorage(new SafNative());
    }
}
