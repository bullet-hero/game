using System;
using BH.Shared.Logging;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace BH.Specifics.RuStore
{
    // Flexible updates only. The download runs in the background and the next check finds it DOWNLOADED,
    // so no install-state listener is registered. An AppUpdateInfo is spent by one startUpdateFlow.

    /// <summary> The RuStore in-app updates flow. </summary>
    internal static class RuStoreAppUpdate
    {
        /// <summary> <c>ru.rustore.sdk.appupdate.manager.factory.RuStoreAppUpdateManagerFactory</c>, a Kotlin
        /// object. </summary>
        private const string FactoryClass =
            "ru.rustore.sdk.appupdate.manager.factory.RuStoreAppUpdateManagerFactory";

        /// <summary> <c>ru.rustore.sdk.appupdate.model.AppUpdateOptions$Builder</c>. </summary>
        private const string OptionsBuilderClass = "ru.rustore.sdk.appupdate.model.AppUpdateOptions$Builder";

        /// <summary> <c>InstallStatus.DOWNLOADED</c>. </summary>
        private const int InstallStatusDownloaded = 1;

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
            if (!RuStoreAvailability.IsInstalled) return false;

            try
            {
                var manager = Manager();
                using var request = manager.Call<AndroidJavaObject>("getAppUpdateInfo");
                using var info = await RuStoreTaskListener.Await(request);
                if (info == null) return false;

                if (info.Call<int>("getInstallStatus") == InstallStatusDownloaded) return true;
                if (info.Call<int>("getUpdateAvailability") != UpdateAvailable) return false;
                if (!info.Call<bool>("isUpdateTypeAllowed", AppUpdateTypeFlexible)) return false;

                using var options = FlexibleOptions();
                using var flow = manager.Call<AndroidJavaObject>("startUpdateFlow", info, options);
                using var _ = await RuStoreTaskListener.Await(flow);
                return false;
            }
            catch (Exception exception)
            {
                BHLogger.LogWarning($"RuStore update check failed: {exception.Message}", null,
                    nameof(RuStoreAppUpdate));
                return false;
            }
        }

        /// <summary> Restarts into the downloaded update. Never throws. </summary>
        public static void Complete()
        {
            if (!RuStoreAvailability.IsInstalled) return;

            try
            {
                using var options = FlexibleOptions();
                Manager().Call<AndroidJavaObject>("completeUpdate", options)?.Dispose();
            }
            catch (Exception exception)
            {
                BHLogger.LogWarning($"RuStore update install failed: {exception.Message}", null,
                    nameof(RuStoreAppUpdate));
            }
        }

        private static AndroidJavaObject Manager()
        {
            if (_manager != null) return _manager;

            using var activity = RuStoreAvailability.CurrentActivity();
            using var factoryClass = new AndroidJavaClass(FactoryClass);
            using var factory = factoryClass.GetStatic<AndroidJavaObject>("INSTANCE");
            _manager = factory.Call<AndroidJavaObject>("create", activity);
            return _manager;
        }

        private static AndroidJavaObject FlexibleOptions()
        {
            using var builder = new AndroidJavaObject(OptionsBuilderClass);
            using var typed = builder.Call<AndroidJavaObject>("appUpdateType", AppUpdateTypeFlexible);
            return typed.Call<AndroidJavaObject>("build");
        }
    }
}
