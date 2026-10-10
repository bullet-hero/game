using BH.GamePlayer;
using BH.GamePlayer.Bots.Reflex;
using BH.GamePlayer.Bots.Warm;
using BH.Services.Root.Models;
using BH.Services.Shared;
using BH.Services.Shared.Avatars;

namespace BH.Services.Root.Services.Bots
{
    // The union of what every driver wants, so BotService.CreateDriver stays a static function of its
    // arguments and the kind-to-driver mapping is testable. Docs/Bots/README.md section 4.

    /// <summary> The dependency set a bot driver is built from. </summary>
    public readonly struct BotDependencies
    {
        public readonly GameData GameData;
        public readonly PlayData PlayData;
        public readonly PlayerService PlayerService;
        public readonly LevelPlayer Player;
        public readonly LevelPlayerSettings PlayerSettings;
        public readonly ReflexBotSettings ReflexSettings;
        public readonly WarmBotSettings WarmSettings;
        public readonly AvatarSettings AvatarSettings;

        // No gameplay rule rides here: AvatarRules.DamageTimeout is a constant both sides read.

        public BotDependencies(GameData gameData, PlayData playData, PlayerService playerService,
            LevelPlayer player, LevelPlayerSettings playerSettings, ReflexBotSettings reflexSettings,
            WarmBotSettings warmSettings, AvatarSettings avatarSettings)
        {
            GameData = gameData;
            PlayData = playData;
            PlayerService = playerService;
            Player = player;
            PlayerSettings = playerSettings;
            ReflexSettings = reflexSettings;
            WarmSettings = warmSettings;
            AvatarSettings = avatarSettings;
        }
    }
}
