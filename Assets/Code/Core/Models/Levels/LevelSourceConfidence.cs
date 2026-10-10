namespace BH.Core.Models.Levels
{
    // How sure a source is that a level belongs to this player, not where it is. The values are three FACTS:
    // NotListed (the source answered and did not name it), Unverified (it did not answer: never claim an
    // account fact out of a network failure). Confirmed is ZERO, so one-way-of-looking sources never name it.

    /// <summary> Whether the source that produced an entry vouches for it. </summary>
    public enum LevelSourceConfidence : byte
    {
        /// <summary> The source listed this level as the player's. </summary>
        Confirmed = 0,

        /// <summary> The source answered and did not list it - it was found some other way. </summary>
        NotListed = 1,

        /// <summary> The source could not be asked at all, so nothing about this is confirmed and
        /// nothing about it is missing either. </summary>
        Unverified = 2,
    }
}
