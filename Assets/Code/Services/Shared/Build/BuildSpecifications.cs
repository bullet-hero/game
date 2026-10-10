namespace BH.Services.Shared.Build
{
    // Read in exactly one place; the three BH_BUILD_* symbols come from the Build Profile (BUILD_CLIENT.md).
    // The halves fall back differently: a missing PLATFORM symbol degrades to Unity's own define, a missing
    // CHANNEL to Independent, the least restricted answer. Why: BUILD_SPECIFICATIONS.md

    /// <summary> The platform and distribution channel this build was compiled for. </summary>
    public static class BuildSpecifications
    {
        /// <summary> The platform, from BH_BUILD_&lt;PLATFORM&gt; or, failing that, Unity's own. </summary>
        public static GamePlatform GetPlatform()
        {
#if BH_BUILD_WIN
            return GamePlatform.Windows;
#elif BH_BUILD_LINUX
            return GamePlatform.Linux;
#elif BH_BUILD_MACOS
            return GamePlatform.MacOS;
#elif BH_BUILD_ANDROID
            return GamePlatform.Android;
#elif BH_BUILD_IOS
            return GamePlatform.IOS;
#elif UNITY_STANDALONE_WIN
            return GamePlatform.Windows;
#elif UNITY_STANDALONE_LINUX
            return GamePlatform.Linux;
#elif UNITY_STANDALONE_OSX
            return GamePlatform.MacOS;
#elif UNITY_ANDROID
            return GamePlatform.Android;
#elif UNITY_IOS
            return GamePlatform.IOS;
#else
            return GamePlatform.Undefined;
#endif
        }

        /// <summary> The distribution channel, from BH_BUILD_&lt;CHANNEL&gt;. </summary>
        public static GameDistributionChannel GetDistributionChannel()
        {
#if BH_BUILD_STEAM
            return GameDistributionChannel.Steam;
#elif BH_BUILD_GOOGLEPLAY
            return GameDistributionChannel.GooglePlay;
#elif BH_BUILD_APPSTORE
            return GameDistributionChannel.AppStore;
#elif BH_BUILD_RUSTORE
            return GameDistributionChannel.RuStore;
#elif BH_BUILD_VKPLAY
            return GameDistributionChannel.VkPlay;
#else
            return GameDistributionChannel.Independent;
#endif
        }
    }
}