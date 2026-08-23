namespace BH.Services.Shared.Build
{
    // WHICH build this is, decided at compile time by the scripting symbols BUILD_CLIENT.md defines
    // and read in exactly one place. Every build sets three of them - BH_BUILD_<PLATFORM>,
    // BH_BUILD_<CHANNEL> and BH_BUILD_<PLATFORM>_<CHANNEL> - from the Build Profile that produces it.
    // The combined symbol is what per-build CODE gates on (an `#if`, or an asmdef's
    // defineConstraints); this type answers the same question as data, for everything that has to
    // branch at runtime or pick a config asset.
    //
    // A symbol rather than a field on an asset, because a hand-switched field is one someone
    // eventually forgets: the failure is a Google Play build shipping another store's links with
    // nothing in the project able to notice. A symbol travels with the profile that produced the
    // binary.
    //
    // THE TWO HALVES FALL BACK DIFFERENTLY, and that asymmetry is the point:
    // - The PLATFORM is knowable without any of our symbols, since Unity defines its own. So a
    //   missing BH_BUILD_<PLATFORM> degrades to Unity's answer, which is never a lie - and the
    //   Editor, which sets none of ours, still reports the platform it is actually running on.
    // - The CHANNEL is not knowable from anything but our own symbol. A build with none is exactly
    //   what Independent means (BH site, GitHub, torrents), so that is what it degrades to - the
    //   least restricted answer, which shows an author everything rather than hiding it.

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