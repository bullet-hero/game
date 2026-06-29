using System;
using BH.Services.Root;
using BH.Services.Root.Models;
using BH.Services.Root.Services;
using UniRx;
using VContainer.Unity;

namespace BH.Services.Game
{
    public class GameService : IInitializable, IDisposable
    {
        private readonly PlayerService _playerService;

        private readonly CompositeDisposable _disposables;

        public GameService(PlayerService playerService)
        {
            _playerService = playerService;
            _disposables = new CompositeDisposable(4);
        }

        public void Initialize()
        {
            _playerService.LevelTimeSimulated.Subscribe(OnTimeSimulated).AddTo(_disposables);
        }
        public void Dispose()
        {
            _disposables.Dispose();
        }

        private void OnTimeSimulated(PlayData playData)
        {
            if (playData.timeLevel >= _playerService.SecondsLength)
            {
                playData.timeLevel = _playerService.SecondsLength;
                _playerService.Stop();
            }
        }
    }
}