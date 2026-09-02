namespace BH.Services.Editor.Build
{
    // THE THIRD AXIS THAT IS NOT A THIRD AXIS. Platform and channel are what a build IS, and both
    // reach the running game as data (`GamePlatform`, `GameDistributionChannel`) because screens
    // branch on them. A variant is how a build was COMPILED, and nothing at runtime may branch on
    // it - `Debug.isDebugBuild` already answers the only question anyone asks. So there is no
    // BH_BUILD_<VARIANT> symbol, no runtime enum, and this type lives in the Editor alone.
    //
    // What the variant actually moves is two things and no more: whether `BH_USE_BURST` is defined,
    // and whether the profile is a Development Build. The first is the load-bearing one - every
    // [BurstCompile] in the project sits behind that symbol, so a build without it runs the managed
    // path (the bot's rasterizer at 22 ms a tick rather than 0.6), which is what an author wants
    // while stepping through a job and what a player must never get.

    /// <summary> How a build is compiled, as opposed to which build it is. </summary>
    public enum BuildProfileVariant : byte
    {
        /// <summary> Ships: Burst on, not a development build. </summary>
        Release = 0,

        /// <summary> Debugs: Burst off so the debugger can step in, development build on. </summary>
        Debug = 1,
    }
}
