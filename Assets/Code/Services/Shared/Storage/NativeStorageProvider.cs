namespace BH.Services.Shared.Storage
{
    // HOW `Services` REACHES AN ANDROID API IT CANNOT SEE, and it is deliberately the same three
    // lines `SteamWorkshopSourceProvider` is. `Specifics.Android` compiles only under
    // `UNITY_ANDROID`, so in every desktop build that assembly does not exist at all - and an `#if`
    // around each call site is exactly what the "an integration lives in its own assembly" rule
    // exists to keep out of the services.
    //
    // So the dependency is INVERTED: this side owns the field, its default answer is "there is no
    // native storage", and the side that can actually answer installs itself on startup. A build
    // with no Android assembly simply never sets it, and every caller takes the desktop branch it
    // already had to write.
    //
    // `IsAvailable` ASKS THE IMPLEMENTATION, not just whether one is installed. `Specifics.Android`
    // compiles in the Editor whenever the Android build target is active - which is the whole reason
    // it is gated on `UNITY_ANDROID` rather than `includePlatforms` - and in the Editor there is no
    // JVM to talk to. One property answers both questions so no caller has to know that.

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
