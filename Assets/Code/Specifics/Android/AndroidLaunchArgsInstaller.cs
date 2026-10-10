using System;
using BH.Services.Shared.Launch;
using BH.Shared.Logging;
using UnityEngine;

namespace BH.Specifics.Android
{
    // The Android half of `LaunchArgsResolver.PlatformArgs`: arguments ride in one string extra `bh` (not
    // Unity's own `unity`, which is the engine's), split like a typed line. Read LAZILY, when
    // LaunchArgsService asks; installing touches no JNI.

    /// <summary> Installs the intent's `bh` extra as launch arguments. </summary>
    internal static class AndroidLaunchArgsInstaller
    {
        private const string ExtraKey = "bh";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetForSession() => LaunchArgsResolver.PlatformArgs = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install() => LaunchArgsResolver.PlatformArgs = ReadIntentArgs;

        private static string[] ReadIntentArgs()
        {
            // A malformed intent must not stop the boot - the parser's own discipline, one level up.
            try
            {
                using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
                if (activity == null) return null;

                using var intent = activity.Call<AndroidJavaObject>("getIntent");
                var line = intent?.Call<string>("getStringExtra", ExtraKey);
                return LaunchArgsParser.Split(line);
            }
            catch (Exception exception)
            {
                BHLogger.LogWarning($"Intent extra '{ExtraKey}' could not be read: {exception.Message}");
                return null;
            }
        }
    }
}
