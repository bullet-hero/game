using System;
using BH.GamePlayer;
using BH.GamePlayer.Models;
using BH.SDK.Rules;
using BH.Shared.Logging;
using UniRx;
using UnityEngine;
using VContainer.Unity;

namespace BH.Services.Shared
{
    public class GameCycleService : IInitializable, IDisposable
    {
        private readonly LevelPlayer _player;
        private readonly GameData _gameData;

        // A DEADLINE, not a flag: a respawn grace window and the hit ending it overlap, and with a bool the
        // shorter cleared the longer early. Time.time is PlayerService's clock, so a pause does not stretch
        // the window.
        private float _damageBlockedUntil;

        /// <summary> Whether a collision right now would be ignored. </summary>
        public bool DamageTimeout => Time.time < _damageBlockedUntil;

        public int LifeCount { get; private set; }
        public bool IsAlive { get; private set; }

        public float GetAliveProgress() => _gameData.PlayerInfo.Immortality ? 1f
            : LifeCount / (float)_gameData.PlayerInfo.LifeCount;
        
        private readonly Subject<Unit> _gameAlive = new();
        private readonly Subject<CollisionResult> _gameDamage = new();
        private readonly Subject<Unit> _gameDeath = new();
        
        public IObservable<Unit> GameAlive => _gameAlive;
        public IObservable<CollisionResult> GameDamage => _gameDamage;
        public IObservable<Unit> GameDeath => _gameDeath;

        private readonly CompositeDisposable _disposables = new();
        
        public GameCycleService(LevelPlayer player, GameData gameData)
        {
            _player = player;
            _gameData = gameData;
        }
        public void Initialize()
        {
            _player.OverlapDetectionProvider.IsCollided.Subscribe(ProcessDamage).AddTo(_disposables);
        }
        public void Dispose()
        {
            _disposables.Dispose();
        }

        public void Start()
        {
            ObserveAlive();
            LifeCount = _gameData.PlayerInfo.LifeCount;
        }

        // Never shortens what is already open: a respawn landing inside a hit's own timeout must not
        // hand the player back a hitbox the hit had taken away.

        /// <summary> Ignores collisions for the next <paramref name="seconds"/>. </summary>
        public void BlockDamage(float seconds)
        {
            var until = Time.time + seconds;
            if (until > _damageBlockedUntil) _damageBlockedUntil = until;
        }
        // NOT Start(): it raises GameAlive, which every screen reads as "a run began". A heal moves only the
        // count (GameAvatarService pushes SetLives every frame). Refuses while dead: the result window and a
        // rewind restore the count themselves.

        /// <summary> Refills the life count to what the launch gave the run. </summary>
        public void RestoreLives()
        {
            if (!IsAlive) return;

            var full = _gameData.PlayerInfo.LifeCount;
            if (LifeCount >= full) return;

            LifeCount = full;
            BHLogger.Log<GameCycleService>($"Restore lives, health={LifeCount}");
        }

        // ZEN IS HIT, ONLY NEVER KILLED: the whole damage response runs (shove, shield, hit count, debounce);
        // only the life count and the death are skipped. NoCollision (LevelPlayerInfo) never reaches this
        // method.

        public void ProcessDamage(CollisionResult collisionResult)
        {
            if (DamageTimeout) return;

            if (_gameData.PlayerInfo.Immortality)
            {
                BHLogger.Log<GameCycleService>("Process damage, immortal");
                _gameDamage.OnNext(collisionResult);
                BlockDamage(AvatarRules.DamageTimeout);
                return;
            }

            if (LifeCount <= 0) return;
            
            LifeCount--;
            BHLogger.Log<GameCycleService>($"Process damage, health={LifeCount}");
            _gameDamage.OnNext(collisionResult);
            BlockDamage(AvatarRules.DamageTimeout);
            
            if (LifeCount <= 0) ProcessDeath();
        }
        public void ProcessDeath()
        {
            LifeCount = 0;
            ObserveDeath();
        }

        private void ObserveAlive()
        {
            if (IsAlive) return;
            BHLogger.Log<GameCycleService>("GameAlive");
            IsAlive = true;
            _gameAlive.OnNext(Unit.Default);
        }
        private void ObserveDeath()
        {
            if (!IsAlive) return;
            BHLogger.Log<GameCycleService>("GameDeath");
            IsAlive = false;
            _gameDeath.OnNext(Unit.Default);
        }
    }
}