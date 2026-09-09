namespace BH.Services.Editor.Build
{
    // THE THIRD AXIS THAT IS NOT A THIRD AXIS. Platform and channel are what a build IS, and both
    // reach the running game as data (`GamePlatform`, `GameDistributionChannel`) because screens
    // branch on them. A variant is how a build was COMPILED, and nothing at runtime may branch on
    // it - `Debug.isDebugBuild` already answers the only question anyone asks. So there is no
    // BH_BUILD_<VARIANT> symbol, no runtime enum, and this type lives in the Editor alone.
    //
    // What the variant moves is a CLOSED list, and `BuildProfileGenerator` writes all of it:
    // whether `BH_USE_BURST` and `BH_NO_CHECKS` are defined, whether the profile is a Development
    // Build, and - since both variants have to be measurable - how each one is profiled.
    //
    // The Burst symbol is the load-bearing one. Every [BurstCompile] in the project sits behind it,
    // so a build without it runs the managed path (the bot's rasterizer at 22 ms a tick rather than
    // 0.6), which is what an author wants while stepping through a job and what a player must never
    // get.
    //
    // `BH_NO_CHECKS` is the same shape one layer down, for the managed code Burst never reaches:
    // every [Il2CppSetOption] sits behind it, so a Debug build keeps il2cpp's null and array bounds
    // checks and a bad index is an exception with a stack rather than a wild write that corrupts
    // something else and crashes later. It is REVERSIBLE BY VARIANT for exactly that reason - a
    // Release-only crash is reproduced by building the same pair as Debug, and the checks come
    // back with no source change. It means nothing outside IL2CPP; a Mono player and the Editor
    // read no [Il2CppSetOption] whether or not the symbol is defined, which is also why no test
    // can observe it. `docs/issues/IL2CPP_CHECKS.md` is which types opted in and why.
    //
    // PROFILING IS ONE INTENT EXPRESSED TWICE, which is why it belongs to the variant rather than
    // to the platform-channel pair. Debug autoconnects the profiler, because it is already a
    // development build and connecting on launch is what catches a startup frame. Release turns on
    // Android's Profileable Shell, new in 6.6, which is the only way a non-development build is
    // profilable by Android's system tools at all - and a Release build is the only place this
    // project's performance numbers can honestly be taken, since Burst is on there and nowhere else.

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
