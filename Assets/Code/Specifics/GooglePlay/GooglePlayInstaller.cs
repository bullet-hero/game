using System;
using BH.Services.Shared.Store;
using BH.Specifics.Shared.Store;
using UnityEngine;

namespace BH.Specifics.GooglePlay
{
    // Installed INTO the store seams `Services.Shared` owns, like AndroidStorageInstaller; BeforeSceneLoad
    // is ahead of RootScope, SubsystemRegistration drops a previous session's delegates and manager.

    /// <summary> Installs Google Play review and updates into the store seams. </summary>
    internal static class GooglePlayInstaller
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetForSession()
        {
            StoreReview.Request = null;
            StoreUpdates.Check = null;
            StoreUpdates.Complete = null;
            PlayAppUpdate.ResetForSession();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install()
        {
            StoreReview.Request = StoreReviewThrottle.Wrap(PlayReview.RequestAsync,
                () => PlayerPrefs.GetString(StoreReviewThrottle.StorageKey),
                v =>
                {
                    PlayerPrefs.SetString(StoreReviewThrottle.StorageKey, v);
                    PlayerPrefs.Save();
                },
                () => DateTime.UtcNow);
            StoreUpdates.Check = PlayAppUpdate.CheckAsync;
            StoreUpdates.Complete = PlayAppUpdate.Complete;
        }
    }
}
