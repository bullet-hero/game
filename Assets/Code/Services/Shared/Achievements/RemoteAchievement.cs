using System;

namespace BH.Services.Shared.Achievements
{
    /// <summary> One achievement as a platform reports it, under the catalog's id. </summary>
    public readonly struct RemoteAchievement
    {
        /// <summary> The catalog id, already mapped back from the platform's own. </summary>
        public readonly string Id;

        public readonly bool Unlocked;

        /// <summary> When the platform says it unlocked, UTC; default when it did not. </summary>
        public readonly DateTime UnlockedUtc;

        public RemoteAchievement(string id, bool unlocked, DateTime unlockedUtc)
        {
            Id = id;
            Unlocked = unlocked;
            UnlockedUtc = unlockedUtc;
        }
    }
}
