using System;
using BH.Services.Shared.Store;
using BH.Specifics.Shared.Store;
using UnityEngine;

namespace BH.Specifics.RuStore
{
    // Installed INTO the store seams `Services.Shared` owns, like GooglePlayInstaller; BeforeSceneLoad is
    // ahead of RootScope, SubsystemRegistration drops a previous session's delegates and caches.

    /// <summary> Installs RuStore review and updates into the store seams. </summary>
    internal static class RuStoreInstaller
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetForSession()
        {
            StoreReview.Request = null;
            StoreUpdates.Check = null;
            StoreUpdates.Complete = null;
            RuStoreAvailability.ResetForSession();
            RuStoreAppUpdate.ResetForSession();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install()
        {
            StoreReview.Request = StoreReviewThrottle.Wrap(RuStoreReview.RequestAsync,
                () => PlayerPrefs.GetString(StoreReviewThrottle.StorageKey),
                v =>
                {
                    PlayerPrefs.SetString(StoreReviewThrottle.StorageKey, v);
                    PlayerPrefs.Save();
                },
                () => DateTime.UtcNow);
            StoreUpdates.Check = RuStoreAppUpdate.CheckAsync;
            StoreUpdates.Complete = RuStoreAppUpdate.Complete;
        }
    }
}
