using System;
using BH.Shared.Logging;
using UnityEngine;

namespace BH.Specifics.RuStore
{
    /// <summary> Whether the RuStore app is on the device; false keeps both features from calling their
    /// SDK. </summary>
    internal static class RuStoreAvailability
    {
        /// <summary> <c>ru.rustore.sdk.core.util.RuStoreUtils</c>, a Kotlin object. </summary>
        private const string UtilsClass = "ru.rustore.sdk.core.util.RuStoreUtils";

        private static bool? _installed;

        /// <summary> Asked once per session; a negative answer is logged once. </summary>
        public static bool IsInstalled => _installed ??= Ask();

        /// <summary> Forgets the answer of a previous play session. </summary>
        public static void ResetForSession() => _installed = null;

        /// <summary> <c>UnityPlayer.currentActivity</c>; the caller disposes it. </summary>
        public static AndroidJavaObject CurrentActivity()
        {
            using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            return player.GetStatic<AndroidJavaObject>("currentActivity");
        }

        private static bool Ask()
        {
            try
            {
                using var activity = CurrentActivity();
                using var utilsClass = new AndroidJavaClass(UtilsClass);
                using var utils = utilsClass.GetStatic<AndroidJavaObject>("INSTANCE");
                if (utils.Call<bool>("isRuStoreInstalled", activity)) return true;

                BHLogger.Log("RuStore is not installed - review and updates are off.", null,
                    nameof(RuStoreAvailability));
                return false;
            }
            catch (Exception exception)
            {
                BHLogger.LogWarning($"RuStore availability check failed: {exception.Message}", null,
                    nameof(RuStoreAvailability));
                return false;
            }
        }
    }
}
