namespace BH.Shared.Progress
{
    // Named after what the PLAYER is waiting for, not after the method that happens to be running.
    // There is deliberately no percentage anywhere in this system: every stage below is one sweep over
    // the whole level with no honest halfway point, so a bar would either lie or tick once per stage -
    // which is what the stage name already says, in words.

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
    }
}
