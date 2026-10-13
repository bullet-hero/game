using System;
using BH.Shared.Logging;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace BH.Specifics.RuStore
{
    // RuStore decides whether the sheet is shown (quota, sign-in); showing nothing is not an error.
    // ReviewInfo lives about five minutes: requested right before the launch, never cached.
    // The throttle in front of this is StoreReviewThrottle.

    /// <summary> The RuStore in-app review flow. </summary>
    internal static class RuStoreReview
    {
        /// <summary> <c>ru.rustore.sdk.review.RuStoreReviewManagerFactory</c>, a Kotlin object. </summary>
        private const string FactoryClass = "ru.rustore.sdk.review.RuStoreReviewManagerFactory";

        /// <summary> Requests and launches the review flow. Never throws. </summary>
        public static async UniTask RequestAsync()
        {
            if (!RuStoreAvailability.IsInstalled) return;

            try
            {
                using var activity = RuStoreAvailability.CurrentActivity();
                using var factoryClass = new AndroidJavaClass(FactoryClass);
                using var factory = factoryClass.GetStatic<AndroidJavaObject>("INSTANCE");
                using var manager = factory.Call<AndroidJavaObject>("create", activity);

                using var request = manager.Call<AndroidJavaObject>("requestReviewFlow");
                using var info = await RuStoreTaskListener.Await(request);
                if (info == null) return;

                using var launch = manager.Call<AndroidJavaObject>("launchReviewFlow", info);
                using var _ = await RuStoreTaskListener.Await(launch);
            }
            catch (Exception exception)
            {
                BHLogger.LogWarning($"RuStore review failed: {exception.Message}", null,
                    nameof(RuStoreReview));
            }
        }
    }
}
