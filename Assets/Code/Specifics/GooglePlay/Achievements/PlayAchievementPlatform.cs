using System;
using System.Collections.Generic;
using System.Threading;
using BH.Services.Shared.Achievements;
using BH.Shared.Logging;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace BH.Specifics.GooglePlay.Achievements
{
    // JNI over Play Games Services v2, which GooglePlay.androidlib links only once games-ids.xml carries a
    // project id; without it, or with no GooglePlayId in the catalog, this is never available.
    // Docs/Architecture/ACHIEVEMENTS.md, "Platforms"

    /// <summary> <see cref="IAchievementPlatform"/> over Play Games' <c>AchievementsClient</c>. </summary>
    internal sealed class PlayAchievementPlatform : IAchievementPlatform
    {
        private const string PlayGamesClass = "com.google.android.gms.games.PlayGames";
        private const string SdkClass = "com.google.android.gms.games.PlayGamesSdk";

        // Achievement.STATE_UNLOCKED in the Java API.
        private const int StateUnlocked = 0;

        private bool? _linked;
        private bool _initialized;

        public bool IsAvailable => HasAnyId() && IsLinked();

        public async UniTask<IReadOnlyList<RemoteAchievement>> LoadAsync(IReadOnlyList<AchievementDefinition> catalog,
            CancellationToken token)
        {
            var byPlayId = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var definition in catalog)
                if (!string.IsNullOrEmpty(definition.GooglePlayId))
                    byPlayId[definition.GooglePlayId] = definition.Id;

            using var activity = PlayActivity.Current();
            EnsureInitialized(activity);

            using var games = new AndroidJavaClass(PlayGamesClass);
            using (var signIn = games.CallStatic<AndroidJavaObject>("getGamesSignInClient", activity))
            using (var authTask = signIn.Call<AndroidJavaObject>("isAuthenticated"))
            {
                using var auth = await PlayTaskListener.Await(authTask);
                await UniTask.SwitchToMainThread(token);
                if (auth == null || !auth.Call<bool>("isAuthenticated"))
                    throw new InvalidOperationException("The player is not signed in to Play Games");
            }

            var result = new List<RemoteAchievement>();
            using var client = games.CallStatic<AndroidJavaObject>("getAchievementsClient", activity);
            using var loadTask = client.Call<AndroidJavaObject>("load", false);
            using var annotated = await PlayTaskListener.Await(loadTask);
            await UniTask.SwitchToMainThread(token);
            if (annotated == null) throw new InvalidOperationException("Play Games did not load the achievements");

            using var buffer = annotated.Call<AndroidJavaObject>("get");
            if (buffer == null) return result;

            try
            {
                var count = buffer.Call<int>("getCount");
                for (var i = 0; i < count; i++)
                {
                    using var achievement = buffer.Call<AndroidJavaObject>("get", i);
                    var playId = achievement.Call<string>("getAchievementId");
                    if (playId == null || !byPlayId.TryGetValue(playId, out var id)) continue;

                    var unlocked = achievement.Call<int>("getState") == StateUnlocked;
                    var utc = unlocked
                        ? DateTimeOffset.FromUnixTimeMilliseconds(achievement.Call<long>("getLastUpdatedTimestamp")).UtcDateTime
                        : default;
                    result.Add(new RemoteAchievement(id, unlocked, utc));
                }
            }
            finally
            {
                buffer.Call("release");
            }

            return result;
        }

        public void Unlock(AchievementDefinition definition)
        {
            if (definition == null || string.IsNullOrEmpty(definition.GooglePlayId) || !_initialized) return;

            try
            {
                using var activity = PlayActivity.Current();
                using var games = new AndroidJavaClass(PlayGamesClass);
                using var client = games.CallStatic<AndroidJavaObject>("getAchievementsClient", activity);
                client.Call("unlock", definition.GooglePlayId);
            }
            catch (Exception e)
            {
                BHLogger.LogWarning($"Play Games could not unlock {definition.Id} ({e.Message})", null,
                    nameof(PlayAchievementPlatform));
            }
        }

        private void EnsureInitialized(AndroidJavaObject activity)
        {
            if (_initialized) return;

            using var sdk = new AndroidJavaClass(SdkClass);
            sdk.CallStatic("initialize", activity);
            _initialized = true;
        }

        private static bool HasAnyId()
        {
            foreach (var definition in AchievementCatalog.All)
                if (!string.IsNullOrEmpty(definition.GooglePlayId))
                    return true;
            return false;
        }

        // A missing class throws on construction: the module was built without Play Games.
        private bool IsLinked()
        {
            if (_linked.HasValue) return _linked.Value;

            try
            {
                using var _ = new AndroidJavaClass(PlayGamesClass);
                _linked = true;
            }
            catch (Exception)
            {
                _linked = false;
            }

            return _linked.Value;
        }
    }
}
