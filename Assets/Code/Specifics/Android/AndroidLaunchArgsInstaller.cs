using System;
using BH.Services.Shared.Launch;
using BH.Shared.Logging;
using UnityEngine;

namespace BH.Specifics.Android
{
    // THE ANDROID HALF OF `LaunchArgsResolver.PlatformArgs`. A phone is started by an intent, not a
    // command line, so the arguments ride in one string extra and are split exactly like a typed line:
    //
    //   adb shell am start -S -n com.vertoker.BulletHero/com.unity3d.player.UnityPlayerGameActivity
    //       -e bh "--frame-stats --camera-path direct"
    //
    // `bh` RATHER THAN UNITY'S OWN `unity` EXTRA: that one is the engine's, read for its single-dash
    // switches, and whether a player sees it in `Environment.GetCommandLineArgs()` is not something
    // this project controls. A key of our own is read by us and by nobody else.
    //
    // Read LAZILY, when `LaunchArgsService` asks - once, while the root container is built, at which
    // point the activity exists. Installing touches no JNI at all.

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
