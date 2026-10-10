namespace BH.Shared.Progress
{
    // Named after what the PLAYER waits for. A percentage is the exception: a stage that sweeps the
    // level once has no honest halfway point, so only stages that count something offer a number via
    // ILoadingProgress and the rest decline by never calling. A fake one would be the original mistake.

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
        /// Has an honest fraction behind it, and reports a number through
        /// <see cref="ILoadingProgress.ReportProgress"/>. </summary>
        Baking = 8,

        // The only stage that is not a level operation: it keeps the other numbers honest (tearing a
        // container down inflated Reading, which means "time on disk"). Its text deliberately reads
        // plain "Loading" (`root_loading_unloading`); the name is for the log. Do not "fix" the value.

        /// <summary> Tearing the outgoing screen down before the incoming one is built. </summary>
        Unloading = 9,

        /// <summary> Packing the player's profile into an archive. Reports bytes packed. </summary>
        Exporting = 10,

        /// <summary> Unpacking a profile archive and applying it. Several sweeps of different kinds,
        /// so it offers no number. </summary>
        Importing = 11,
    }
}