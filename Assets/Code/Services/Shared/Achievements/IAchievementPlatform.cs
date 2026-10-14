using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace BH.Services.Shared.Achievements
{
    // Unlock only: progress is the game's own screen, never a platform stat. The platform maps a catalog
    // entry to its own id (Steam: Id, Play: GooglePlayId) and back. Docs/Architecture/ACHIEVEMENTS.md

    /// <summary> A store's achievements, as the game mirrors its unlocks into them. </summary>
    public interface IAchievementPlatform
    {
        /// <summary> Whether the platform can be asked anything this session. </summary>
        bool IsAvailable { get; }

        /// <summary> Every catalog entry the platform knows, with its state there. An entry the
        /// platform does not list was never created on it. </summary>
        UniTask<IReadOnlyList<RemoteAchievement>> LoadAsync(IReadOnlyList<AchievementDefinition> catalog,
            CancellationToken token);

        /// <summary> Unlocks one entry on the platform; the platform shows its own banner. </summary>
        void Unlock(AchievementDefinition definition);
    }
}
