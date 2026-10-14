using System.Collections.Generic;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Statistics;

namespace BH.Services.Shared.Achievements
{
    /// <summary> Everything the achievements are derived from: the device-wide statistics and one
    /// <see cref="LevelFacts"/> per level with a statistics file. </summary>
    public sealed class AchievementFacts
    {
        private readonly Dictionary<LevelId, LevelFacts> _levels = new();

        /// <summary> The device-wide statistics, held by reference. </summary>
        public GameStatistics Global { get; }

        public IReadOnlyCollection<LevelFacts> Levels => _levels.Values;

        public AchievementFacts(GameStatistics global)
        {
            Global = global ?? new GameStatistics();
        }

        /// <summary> Adds or replaces one level. </summary>
        public void Set(LevelFacts level)
        {
            if (level != null) _levels[level.LevelId] = level;
        }

        public void Remove(LevelId levelId) => _levels.Remove(levelId);

        public void ClearLevels() => _levels.Clear();
    }
}
