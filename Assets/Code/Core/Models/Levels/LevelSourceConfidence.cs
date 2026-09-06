namespace BH.Core.Models.Levels
{
    // HOW SURE A SOURCE IS THAT A LEVEL BELONGS TO THIS PLAYER, which is a different question from
    // where the level is. A source can have two ways of looking - what it is TOLD belongs to the
    // player, and what it FINDS on disk - and those disagree in ordinary ways: content unsubscribed
    // from whose files remain, a folder copied in by hand, a download that stopped half way.
    //
    // THE THREE VALUES ARE THREE DIFFERENT FACTS, not degrees of one. `NotListed` is the source
    // ANSWERING and not naming this level; `Unverified` is the source not answering at all. Telling
    // a player "this is not in your subscriptions" when the truth is "we could not reach Steam" is a
    // claim about their account made out of a network failure, which is why they cannot share a
    // value however similar they look on a card.
    //
    // `Confirmed` IS ZERO, so every source with only one way of looking - the player's own folder,
    // where the listing IS the disk - keeps producing what it always produced without naming this.
    //
    // THE ENUM IS GENERIC, THE WORDING IS NOT. `LevelBrowserView` picks the label, and the two it
    // ships read as Steam ("Not subscribed", "Offline") because the workshop is the only source that
    // looks twice today. A second such source would want its own words rather than a second enum.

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
