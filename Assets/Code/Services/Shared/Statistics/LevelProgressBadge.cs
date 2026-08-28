namespace BH.Services.Shared.Statistics
{
    // THE THREE NUMBERS A LEVEL CARD SHOWS, and nothing else. A card is drawn for every level in a
    // folder on every keystroke of the search field, so what it reads has to be a value it can copy
    // rather than a model it has to walk - and keeping the type this narrow is also what lets the
    // browser take its progress through an interface with no reference to the statistics service at
    // all (see ILevelProgressSource).

    /// <summary> What one level looks like in a list. </summary>
    public readonly struct LevelProgressBadge
    {
        /// <summary> The furthest the player ever got, 0 to 1. </summary>
        public readonly float BestProgress;

        /// <summary> Runs started on this level. </summary>
        public readonly int Attempts;

        /// <summary> Runs that reached the end. </summary>
        public readonly int Clears;

        public LevelProgressBadge(float bestProgress, int attempts, int clears)
        {
            BestProgress = bestProgress;
            Attempts = attempts;
            Clears = clears;
        }

        /// <summary> Whether the level was ever played. A default badge means "not played", which is
        /// a state the card draws as nothing rather than as a zero. </summary>
        public bool HasValue => Attempts > 0;

        /// <summary> Whether the level was ever finished. </summary>
        public bool Cleared => Clears > 0;
    }
}
