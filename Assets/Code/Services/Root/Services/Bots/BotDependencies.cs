using BH.GamePlayer;
using BH.GamePlayer.Bots.Reflex;
using BH.GamePlayer.Bots.Warm;
using BH.Services.Root.Models;
using BH.Services.Shared;
using BH.Services.Shared.Avatars;

namespace BH.Services.Root.Services.Bots
{
    // EVERYTHING A DRIVER COULD NEED, CARRIED AS ONE VALUE. It exists so that resolving a BotKind to
    // a driver is a FUNCTION OF ITS ARGUMENTS rather than a method on a live service - which is what
    // lets BotService.CreateDriver be static, and therefore what lets the mapping be tested without
    // standing up a camera, a volume, a registry and a loaded level.
    //
    // It is deliberately the union of what every driver wants rather than a per-driver bundle: the
    // dispatcher builds whichever kind is asked for and cannot know in advance which one that is. A
    // driver takes what it needs out of it and ignores the rest, which is why the reflex one still
    // lists its seven dependencies in its own constructor - what a driver depends on stays readable
    // at the driver.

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

        // NOTHING IN THIS BUNDLE IS A GAMEPLAY RULE ANY MORE. It used to carry GameSettings too, for
        // one number the warm bot's verifier needs - how long the game ignores a collision after a
        // counted hit - on the grounds that a replay's hit count only means what the run's means
        // while the two read the same number. That is still true, and it is now true for free:
        // AvatarRules.DamageTimeout is a constant both sides read, so there is nothing to pass.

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
