namespace BH.Services.Editor.Build
{
    // How a build was COMPILED, not what it is: nothing at runtime may branch on it (Debug.isDebugBuild
    // answers), so no BH_BUILD_<VARIANT> symbol and no runtime enum. It moves BH_USE_BURST, BH_NO_CHECKS
    // (reversible by variant so a Release-only crash reproduces), Development Build and profiling.

    /// <summary> How a build is compiled, as opposed to which build it is. </summary>
    public enum BuildProfileVariant : byte
    {
        /// <summary> Ships: Burst on, il2cpp's null and array bounds checks off, not a
        /// development build, profileable on Android. </summary>
        Release = 0,

        /// <summary> Debugs: Burst off so the debugger can step in, il2cpp's checks kept so a bad
        /// index throws where it happened, development build on, profiler connected on launch.
        /// </summary>
        Debug = 1,
    }
}
