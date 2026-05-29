using System;
using BH.GamePlayer;
using BH.Services.Game.Models;
using VContainer.Unity;

namespace BH.Services.Game
{
    public class AvatarController : IInitializable, ITickable, IDisposable
    {
        private readonly LevelPlayer _player;

        public readonly AvatarData Data;

        public AvatarController(LevelPlayer player, AvatarData data)
        {
            _player = player;
            Data = data;
        }
        
        public void Initialize()
        {
            
        }
        public void Tick()
        {
            
        }
        public void Dispose()
        {
            
        }
    }
}