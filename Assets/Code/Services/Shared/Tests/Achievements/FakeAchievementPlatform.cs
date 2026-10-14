using System;
using System.Collections.Generic;
using System.Threading;
using BH.Services.Shared.Achievements;
using Cysharp.Threading.Tasks;

namespace BH.Services.Shared.Tests.Achievements
{
    /// <summary> A platform held in memory: which catalog ids exist on it and which are unlocked. Not a
    /// test. </summary>
    internal sealed class FakeAchievementPlatform : IAchievementPlatform
    {
        private readonly Dictionary<string, DateTime?> _created = new(StringComparer.Ordinal);

        public bool IsAvailable { get; set; } = true;
        public List<string> Pushed { get; } = new();

        /// <summary> Creates an entry, unlocked at <paramref name="unlockedUtc"/> or locked when null. </summary>
        public FakeAchievementPlatform With(string id, DateTime? unlockedUtc = null)
        {
            _created[id] = unlockedUtc;
            return this;
        }

        public IReadOnlyList<RemoteAchievement> Snapshot()
        {
            var list = new List<RemoteAchievement>();
            foreach (var (id, unlocked) in _created)
                list.Add(new RemoteAchievement(id, unlocked.HasValue, unlocked ?? default));
            return list;
        }

        public UniTask<IReadOnlyList<RemoteAchievement>> LoadAsync(IReadOnlyList<AchievementDefinition> catalog,
            CancellationToken token) => UniTask.FromResult(Snapshot());

        public void Unlock(AchievementDefinition definition)
        {
            Pushed.Add(definition.Id);
            if (_created.ContainsKey(definition.Id) && !_created[definition.Id].HasValue)
                _created[definition.Id] = DateTime.UtcNow;
        }
    }
}
