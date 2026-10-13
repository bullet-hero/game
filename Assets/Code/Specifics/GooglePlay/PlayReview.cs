using System;
using BH.Shared.Logging;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace BH.Specifics.GooglePlay
{
    // Play decides whether the sheet is shown (its own quota); showing nothing is not an error and is not
    // reported. The throttle in front of this is StoreReviewThrottle.

    /// <summary> The Play In-App Review flow. </summary>
    internal static class PlayReview
    {
        /// <summary> Requests and launches the review flow. Never throws. </summary>
        public static async UniTask RequestAsync()
        {
            try
            {
                using var activity = PlayActivity.Current();
                using var factory = new AndroidJavaClass(
                    "com.google.android.play.core.review.ReviewManagerFactory");
                using var manager = factory.CallStatic<AndroidJavaObject>("create", activity);

                using var request = manager.Call<AndroidJavaObject>("requestReviewFlow");
                using var info = await PlayTaskListener.Await(request);
                await UniTask.SwitchToMainThread();
                if (info == null) return;

                using var launch = manager.Call<AndroidJavaObject>("launchReviewFlow", activity, info);
                using var _ = await PlayTaskListener.Await(launch);
                await UniTask.SwitchToMainThread();
            }
            catch (Exception exception)
            {
                BHLogger.LogWarning($"Play review failed: {exception.Message}", null, nameof(PlayReview));
            }
        }
    }
}
