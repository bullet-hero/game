namespace BH.Services.Shared.Storage
{
    // The dependency is INVERTED: `Specifics.Android` is invisible here, so this side owns the field (default
    // "there is no native storage") and that side installs itself, like `SteamWorkshopSourceProvider`.
    // `IsAvailable` asks the implementation: the Editor compiles it under the Android target, with no JVM.

    /// <summary> Native file-system access, in the builds that have any. </summary>
    public static class NativeStorageProvider
    {
        /// <summary> Installed by `Specifics.Android` on startup. Null in every build shipping no
        /// native storage integration, which is the ordinary case rather than a fault. </summary>
        public static INativeStorage Native;

        /// <summary> Whether a native implementation is installed AND able to answer right now. </summary>
        public static bool IsAvailable => Native != null && Native.IsAvailable;

        /// <summary> The installed implementation, or null when there is none to ask. </summary>
        public static INativeStorage Available => IsAvailable ? Native : null;
    }
}
