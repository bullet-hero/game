namespace BH.Services.Shared.Cloud
{
    // A STATIC field installed by the build's store integration in `Specifics.*` (a lower layer never
    // sees a higher one), reset on SubsystemRegistration by that installer.
    // Docs/Architecture/SPECIFICS_LAYER.md

    /// <summary> The cloud store this build mirrors saves into. </summary>
    public static class CloudStoreProvider
    {
        /// <summary> Null in every build without cloud saves. </summary>
        public static ICloudStore Store;
    }
}
