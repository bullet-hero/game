using System;
using BH.SDK.Agent;
using BH.SDK.Models.Enums.Settings;
using BH.Services.Root.Models;
using BH.Services.Root.Services;
using BH.Services.Shared;
using BH.Services.Shared.Agent;
using VContainer.Unity;

namespace BH.Services.Game.Services
{
    /// <summary> Refuses an MCP navigation away from a run the player is playing; a paused, finished or bot
    /// run may be left. </summary>
    public sealed class GameLeaveGuard : IStartable, IDisposable
    {
        private readonly AppNavigationService _navigation;
        private readonly PlayData _playData;
        private readonly GameData _gameData;
        private IDisposable _guard;

        public GameLeaveGuard(AppNavigationService navigation, PlayData playData, GameData gameData)
        {
            _navigation = navigation;
            _playData = playData;
            _gameData = gameData;
        }

        public void Start() => _guard = _navigation.AddLeaveGuard(Check);

        public void Dispose()
        {
            _guard?.Dispose();
            _guard = null;
        }

        private void Check()
        {
            var bot = _gameData.PlayerInfo.Initialized ? _gameData.PlayerInfo.Bot : BotKind.None;
            if (_playData.playLevel && bot == BotKind.None)
                throw new AgentException(AgentErrorCode.UserBusy,
                    "The player is in a run; pause it or wait for the result.");
        }
    }
}
