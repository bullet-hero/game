using System;
using BH.Shared.Logging;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace BH.Specifics.GooglePlay
{
    // Flexible updates only. The download runs in the background and the next check finds it DOWNLOADED,
    // so no install-state listener is registered.

    /// <summary> The Play In-App Updates flow. </summary>
    internal static class PlayAppUpdate
    {
        /// <summary> <c>InstallStatus.DOWNLOADED</c>. </summary>
        private const int InstallStatusDownloaded = 11;

        /// <summary> <c>UpdateAvailability.UPDATE_AVAILABLE</c>. </summary>
        private const int UpdateAvailable = 2;

        /// <summary> <c>AppUpdateType.FLEXIBLE</c>. </summary>
        private const int AppUpdateTypeFlexible = 0;

        private static AndroidJavaObject _manager;

        /// <summary> Forgets the manager of a previous play session. </summary>
        public static void ResetForSession()
        {
            _manager?.Dispose();
            _manager = null;
        }

        /// <summary> True when a downloaded update waits; otherwise starts a flexible download if one is
        /// offered and answers false. Never throws. </summary>
        public static async UniTask<bool> CheckAsync()
        {
            try
            {
                var manager = Manager();
                using var request = manager.Call<AndroidJavaObject>("getAppUpdateInfo");
                using var info = await PlayTaskListener.Await(request);
                await UniTask.SwitchToMainThread();
                if (info == null) return false;

                if (info.Call<int>("installStatus") == InstallStatusDownloaded) return true;
                if (info.Call<int>("updateAvailability") != UpdateAvailable) return false;
                if (!info.Call<bool>("isUpdateTypeAllowed", AppUpdateTypeFlexible)) return false;

                using var activity = PlayActivity.Current();
                using var optionsClass = new AndroidJavaClass(
                    "com.google.android.play.core.appupdate.AppUpdateOptions");
                using var options = optionsClass.CallStatic<AndroidJavaObject>("defaultOptions",
                    AppUpdateTypeFlexible);
                using var flow = manager.Call<AndroidJavaObject>("startUpdateFlow", info, activity, options);
                using var _ = await PlayTaskListener.Await(flow);
                await UniTask.SwitchToMainThread();
                return false;
            }
            catch (Exception exception)
            {
                BHLogger.LogWarning($"Play update check failed: {exception.Message}", null,
                    nameof(PlayAppUpdate));
                return false;
            }
        }

        /// <summary> Restarts into the downloaded update. Never throws. </summary>
        public static void Complete()
        {
            try
            {
                Manager().Call<AndroidJavaObject>("completeUpdate")?.Dispose();
            }
            catch (Exception exception)
            {
                BHLogger.LogWarning($"Play update install failed: {exception.Message}", null,
                    nameof(PlayAppUpdate));
            }
        }

        private static AndroidJavaObject Manager()
        {
            if (_manager != null) return _manager;

            using var activity = PlayActivity.Current();
            using var factory = new AndroidJavaClass(
                "com.google.android.play.core.appupdate.AppUpdateManagerFactory");
            _manager = factory.CallStatic<AndroidJavaObject>("create", activity);
            return _manager;
        }
    }
}
