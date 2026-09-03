namespace BH.GamePlayer.Models.Effects
{
    // WHAT THE FRAME BUDGET IS ACTUALLY BINDING, which nothing could see before. Both effect budgets
    // are described as the phone lever for what a heavy frame costs, but a lever nobody can read is
    // tuned by guessing: lowering FrameStepBudget does nothing at all while demand sits under it,
    // and the same profile - a GPU pinned at 99% with 87% of its shader time in compute - is
    // produced both by a frame compressing hundreds of steps and by a scene that simply holds a lot
    // of particles. Those two want opposite fixes, and Requested against Budget is what separates
    // them.
    //
    // PEAK IS THE ONE THAT ANSWERS IT. A frame's demand spikes on replays (a slot re-entering the
    // frame rebuilds its graph from empty), so an average is smeared by every quiet frame around
    // them; the question is whether the budget was ever reached at all.

    /// <summary> Last frame's effect simulation demand against the budget it was granted. </summary>
    public readonly struct EffectStepStats
    {
        /// <summary> Simulation steps every live effect asked for, before compression. </summary>
        public readonly int Requested;

        /// <summary> Steps the frame was allowed - UserSettings.Graphics.Effects.FrameStepBudget. </summary>
        public readonly int Budget;

        /// <summary> Highest <see cref="Requested"/> seen since the level started. </summary>
        public readonly int Peak;

        /// <summary> Effect slots that were simulated - hidden ones dispatch nothing. </summary>
        public readonly int Active;

        public EffectStepStats(int requested, int budget, int peak, int active)
        {
            Requested = requested;
            Budget = budget;
            Peak = peak;
            Active = active;
        }

        /// <summary> True while the budget is actually cutting something - the only state in which
        /// lowering it changes what the GPU does. </summary>
        public bool IsBinding => Requested > Budget;

        /// <summary> True if the budget ever bound since the level started. </summary>
        public bool EverBound => Peak > Budget;
    }
}
