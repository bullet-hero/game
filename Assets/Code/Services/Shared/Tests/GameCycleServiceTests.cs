using System.Collections.Generic;
using BH.GamePlayer.Models;
using BH.SDK.Models.Enums.Settings;
using BH.SDK.Models.Primitives;
using NUnit.Framework;
using UniRx;
using Unity.Mathematics;

namespace BH.Services.Shared.Tests
{
    // ZEN IS HIT, IT IS ONLY NEVER KILLED - pinned here because the old shape returned before anything
    // happened and nothing noticed: a Zen run simply had no collisions. Every subscriber (the knockback,
    // the shield, the statistics) hangs off GameDamage, so "the hit is emitted" is the whole of what
    // Zen has to guarantee; "no life is spent and no death follows" is the rest.
    //
    // The service is driven through ProcessDamage directly. Its LevelPlayer is only read by
    // Initialize, which is what subscribes it to the narrowphase, so a null one is enough here.

    /// <summary> <see cref="GameCycleService"/>'s damage response, with and without lives. </summary>
    public class GameCycleServiceTests
    {
        private static readonly CollisionResult Hit = new(new ObjectId(1), new float2(1f, 0f));

        private static GameCycleService Start(int lifeCount, out List<CollisionResult> damage,
            out int[] deaths)
        {
            var gameData = new GameData();
            gameData.SetPlayerInfo(new LevelPlayerInfo(true, BotKind.None, lifeCount, 1f));

            var cycle = new GameCycleService(null, gameData);
            var damageList = new List<CollisionResult>();
            var deathCount = new int[1];
            cycle.GameDamage.Subscribe(damageList.Add);
            cycle.GameDeath.Subscribe(_ => deathCount[0]++);
            cycle.Start();

            damage = damageList;
            deaths = deathCount;
            return cycle;
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Zen_IsHit_ButSpendsNoLifeAndNeverDies()
        {
            var cycle = Start(0, out var damage, out var deaths);

            cycle.ProcessDamage(Hit);

            Assert.AreEqual(1, damage.Count, "a Zen hit reaches every subscriber, the knockback included");
            Assert.AreEqual(Hit.CollisionPoint, damage[0].CollisionPoint);
            Assert.AreEqual(0, cycle.LifeCount);
            Assert.IsTrue(cycle.IsAlive);
            Assert.AreEqual(0, deaths[0]);
            Assert.AreEqual(1f, cycle.GetAliveProgress());
        }

        // The debounce is part of the response, not of the life count: without it one bullet resting
        // on a Zen avatar would shove it and burst every frame.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Zen_HonoursTheDamageTimeout()
        {
            var cycle = Start(0, out var damage, out _);

            cycle.ProcessDamage(Hit);
            cycle.ProcessDamage(Hit);

            Assert.IsTrue(cycle.DamageTimeout);
            Assert.AreEqual(1, damage.Count, "a second collision inside the timeout is ignored");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Lives_AHitSpendsOne()
        {
            var cycle = Start(3, out var damage, out var deaths);

            cycle.ProcessDamage(Hit);

            Assert.AreEqual(1, damage.Count);
            Assert.AreEqual(2, cycle.LifeCount);
            Assert.AreEqual(0, deaths[0]);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Lives_TheLastOneEndsTheRun()
        {
            var cycle = Start(1, out _, out var deaths);

            cycle.ProcessDamage(Hit);

            Assert.AreEqual(0, cycle.LifeCount);
            Assert.IsFalse(cycle.IsAlive);
            Assert.AreEqual(1, deaths[0]);
        }
    }
}
