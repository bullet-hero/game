using System;
using BH.GamePlayer;
using BH.GamePlayer.Models;
using BH.Shared.Logging;
using Cysharp.Threading.Tasks;
using UniRx;
using VContainer.Unity;

namespace BH.Services.Shared
{
    public class GameCycleService : IInitializable, IDisposable
    {
        private readonly LevelPlayer _player;
        private readonly GameData _gameData;
        private readonly GameSettings _settings;

        public bool DamageTimeout { get; private set; }
        public int LifeCount { get; private set; }
        public bool IsAlive { get; private set; }

        public float GetAliveProgress() => _gameData.PlayerInfo.Immortality ? 1f
            : LifeCount / (float)_gameData.PlayerInfo.LifeCount;
        
        private readonly Subject<Unit> _gameAlive = new();
        private readonly Subject<PlayerCollisionResult> _gameDamage = new();
        private readonly Subject<Unit> _gameDeath = new();
        
        public IObservable<Unit> GameAlive => _gameAlive;
        public IObservable<PlayerCollisionResult> GameDamage => _gameDamage;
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
        public void ProcessDamage(PlayerCollisionResult collisionResult)
        {
            if (_gameData.PlayerInfo.Immortality) return;
            if (DamageTimeout) return;
            if (LifeCount <= 0) return;
            
            LifeCount--;
            BHLogger.Log<GameCycleService>($"Process damage, health={LifeCount}");
            _gameDamage.OnNext(collisionResult);
            DamageTimeoutAsync().Forget();
            
            if (LifeCount <= 0) ProcessDeath();
        }
        public void ProcessDeath()
        {
            LifeCount = 0;
            ObserveDeath();
        }

        private async UniTask DamageTimeoutAsync()
        {
            DamageTimeout = true;
            await UniTask.WaitForSeconds(_settings.DamageTimeout);
            DamageTimeout = false;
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