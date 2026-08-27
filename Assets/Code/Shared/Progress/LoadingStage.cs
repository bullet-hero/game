namespace BH.Shared.Progress
{
    // Named after what the PLAYER is waiting for, not after the method that happens to be running.
    //
    // A PERCENTAGE IS THE EXCEPTION, NOT THE RULE, and the rule is still the original one: every stage
    // here but the last is ONE sweep over the whole level with no honest halfway point, so a bar over
    // it would either lie or tick once per stage - which is what the stage name already says, in
    // words. Baking is the one stage that genuinely counts something (frames swept out of frames to
    // sweep), so ILoadingProgress lets a stage OFFER a number and every other stage declines by never
    // calling. Adding a fake one to the rest would put the original mistake back.

    /// <summary> What a long-running level operation is currently doing. </summary>
    public enum LoadingStage
    {
        /// <summary> Nothing is running. </summary>
        None = 0,

        /// <summary> Reading the level off disk and deserializing it. </summary>
        Reading = 1,

        /// <summary> Checking the level against the save-format rules. </summary>
        Validating = 2,

        /// <summary> Loading the textures, fonts and audio the level references. </summary>
        Resources = 3,

        /// <summary> Building the runtime <c>LevelState</c>. Main-thread bound, so this is the stage
        /// that genuinely stutters - see the header on <see cref="ILoadingProgress"/>. </summary>
        Building = 4,

        /// <summary> Writing the level and its metadata back to disk. </summary>
        Saving = 5,

        /// <summary> Creating or importing a level that does not exist yet. </summary>
        Creating = 6,

        /// <summary> Deleting a level's folder. </summary>
        Deleting = 7,

        /// <summary> Working a bot's route out before the run - see <c>Docs/Bots/WARM_BOT.md</c>.
        /// The only stage with an honest fraction behind it, and therefore the only one that reports
        /// a number through <see cref="ILoadingProgress.ReportProgress"/>. </summary>
        Baking = 8,

        // The only stage that is not a level operation at all, and it exists so the OTHER numbers stay
        // honest: leaving a screen tears its whole container down (a loaded level goes with it), which
        // on the way out of a run is the slowest part of the swap. Folded into `Reading` - the stage a
        // screen swap used to open with - it inflated the one measurement that is supposed to mean
        // "time spent on disk".
        //
        // ITS TEXT DOES NOT MATCH ITS NAME, DELIBERATELY: `root_loading_unloading` reads "Loading",
        // plain and unqualified. The name is for the log, which needs to tell this apart from every
        // other stage; the text is for the player, to whom "unloading" names an implementation detail
        // of the thing they asked for. Do not "fix" the value to match the key.

        /// <summary> Tearing the outgoing screen down before the incoming one is built. </summary>
        Unloading = 9,
    }
}