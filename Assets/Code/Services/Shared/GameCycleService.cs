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
        // NOT Start(): that one also raises GameAlive, which every screen reads as "a run began".
        // A heal happens INSIDE a run that never stopped, so the only thing it may move is the
        // count - the ring picks it up on its own, since GameAvatarService pushes SetLives every
        // simulated frame rather than on an event.
        //
        // Refuses while dead on purpose. The only way to be dead here is with the result window up
        // or a rewind in flight, and both of those routes restore the count themselves; topping it
        // up from underneath them would hand the player a life the run had already ended on.

        /// <summary> Refills the life count to what the launch gave the run. </summary>
        public void RestoreLives()
        {
            if (!IsAlive) return;

            var full = _gameData.PlayerInfo.LifeCount;
            if (LifeCount >= full) return;

            LifeCount = full;
            BHLogger.Log<GameCycleService>($"Restore lives, health={LifeCount}");
        }

        // ZEN IS HIT, IT IS ONLY NEVER KILLED. It used to return here before anything happened, so
        // a Zen run had no collisions at all - no shove, no shield, no hit counted - and read as a
        // ghost walking through the level rather than as a player who cannot lose. The whole damage
        // response now runs, debounce included; only the life count and the death are skipped.
        // Walking through bullets is its own launch option (LevelPlayerInfo.NoCollision), which
        // never reaches this method since the collider is sized to nothing.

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