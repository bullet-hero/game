using System;
using BH.GamePlayer;
using BH.GamePlayer.Models;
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
        private readonly GameSettings _settings;

        // A DEADLINE RATHER THAN A FLAG, because two windows can now overlap: a respawn opens one
        // as a grace period (see Services.Game's CheckpointService) and the hit that ends it opens
        // another. With a bool the shorter of the two cleared the longer one early, which reads as
        // the avatar losing its immunity at a moment nothing explains. Time.time is the same real
        // clock PlayerService measures deltas on, so a paused level does not stretch the window -
        // which is what the window is for, a debounce on the RESPONSE rather than on level content.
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
        
        public GameCycleService(LevelPlayer player, GameData gameData, GameSettings settings)
        {
            _player = player;
            _gameData = gameData;
            _settings = settings;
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
        public void ProcessDamage(CollisionResult collisionResult)
        {
            if (_gameData.PlayerInfo.Immortality) return;
            if (DamageTimeout) return;
            if (LifeCount <= 0) return;
            
            LifeCount--;
            BHLogger.Log<GameCycleService>($"Process damage, health={LifeCount}");
            _gameDamage.OnNext(collisionResult);
            BlockDamage(_settings.DamageTimeout);
            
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