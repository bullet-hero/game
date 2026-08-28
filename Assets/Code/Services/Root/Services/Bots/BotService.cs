using System;
using System.Collections.Generic;
using System.Threading;
using BH.GamePlayer;
using BH.GamePlayer.Bots.Reflex;
using BH.GamePlayer.Bots.Warm;
using BH.SDK.Models.Enums.Settings;
using Cysharp.Threading.Tasks;
using BH.Services.Root.Models;
using BH.Services.Shared;
using BH.Services.Shared.Avatars;
using BH.Shared.Logging;
using UniRx;
using UnityEngine;

namespace BH.Services.Root.Services.Bots
{
    // THE ONE PLACE THAT KNOWS THERE IS MORE THAN ONE BOT. Everything above it names a BotKind and
    // nothing else; everything below it is a single IBotDriver that neither knows nor asks which of
    // them it is.
    //
    // It lives HERE rather than in Services.Shared for the reason the reflex driver's own header
    // gives: a driver's validity is decided by PlayData and by PlayerService's lifecycle, and
    // Services.Shared sits below Root and can see neither.
    //
    // WHAT IT OWNS, AND WHY EACH IS HERE RATHER THAN IN A DRIVER:
    //
    // - THE CHOICE IS NOT ONE OF THEM. Whether a bot plays at all, and which, is the screen's
    //   question - LevelPlayerInfo.Bot in game, UserSettings.GameEditor.Player.Bot in the editor -
    //   and it arrives as an argument. This type resolves a kind to a driver and nothing more.
    //
    // - THE PER-FRAME CACHE. This is a root singleton and on an Editor -> Game round trip both
    //   avatar services can legitimately ask within one frame; a driver ticked twice would advance
    //   its own state twice for one frame of level. Caching here means every driver may assume it is
    //   ticked exactly once, which the reflex one's heading smoothing depends on. Same discipline
    //   ControlService applies to its own device sample, for the same reason.
    //
    // - THE SUBSCRIPTIONS. They are attached at construction rather than at first use, so a driver
    //   built halfway through a session cannot miss the discontinuity that built it. Every one of
    //   them means "the frame a bot planned for is not the frame that will play". ForceUpdated is
    //   the editor's whole surface here without this assembly learning that the editor exists: an
    //   edit, an undo, a history-jump step and a reseed all route through it.
    //
    // - LAZINESS. A driver is constructed the first frame its kind is actually asked for, and never
    //   before: a session that never autoplays allocates no lookahead, which is the promise
    //   RootScope's registration comment makes. The drivers are kept once built - a level change
    //   invalidates them, it does not throw them away, exactly as the lookahead's own memory is kept.

    /// <summary>
    /// Resolves a <see cref="BotKind"/> to its driver and hands out one frame of bot input.
    /// </summary>
    public class BotService : IDisposable
    {
        private readonly BotDependencies _dependencies;
        private readonly PlayerService _playerService;

        private readonly CompositeDisposable _disposables = new();
        private readonly Dictionary<BotKind, IBotDriver> _drivers = new();

        // The cache is keyed on the KIND as well as the frame, because two screens asking within one
        // frame is exactly the case it exists for and they may not be asking about the same bot.
        private int _tickedFrame = -1;
        private BotKind _tickedKind = BotKind.None;
        private bool _tickedDriven;
        private AvatarInput _cached = AvatarInput.None;

        public BotService(GameData gameData, PlayData playData, PlayerService playerService,
            LevelPlayer player, LevelPlayerSettings playerSettings, ReflexBotSettings reflexSettings,
            WarmBotSettings warmSettings, AvatarSettings avatarSettings, GameSettings gameSettings)
        {
            _dependencies = new BotDependencies(gameData, playData, playerService, player,
                playerSettings, reflexSettings, warmSettings, avatarSettings, gameSettings);
            _playerService = playerService;

            _playerService.LevelInitialized.Subscribe(_ => Invalidate()).AddTo(_disposables);
            _playerService.LevelStarted.Subscribe(_ => Invalidate()).AddTo(_disposables);
            _playerService.LevelStopped.Subscribe(_ => Invalidate()).AddTo(_disposables);
            _playerService.ForceUpdated.Subscribe(_ => Invalidate()).AddTo(_disposables);
            player.CapacityChanged.Subscribe(c => Reflex?.EnsureCapacity(c)).AddTo(_disposables);
        }

        /// <summary> The reflex bot, or null if this session has never run it. Asked for BY NAME
        /// because what the editor's overlays draw is a clearance field, which is that bot's own -
        /// see <see cref="IBotDriver"/> for why no diagnostics surface sits on the contract. </summary>
        public ReflexBotDriver Reflex
            => _drivers.TryGetValue(BotKind.Reflex, out var driver) ? (ReflexBotDriver)driver : null;

        /// <summary> The warm bot, or null if this session has never run it. Asked for BY NAME for the
        /// same reason the reflex one is: what a screen wants of it - how the bake ended, how many
        /// hits the route still predicts - is that bot's own vocabulary, and hoisting it onto
        /// <see cref="IBotDriver"/> would make every future bot pretend to have a route. </summary>
        public WarmBotDriver Warm
            => _drivers.TryGetValue(BotKind.Warm, out var driver) ? (WarmBotDriver)driver : null;

        /// <summary> Drops what every live driver worked out about the level. </summary>
        public void Invalidate()
        {
            foreach (var driver in _drivers.Values) driver?.Invalidate();
        }

        /// <summary> This frame of input from <paramref name="kind"/>, or false to leave
        /// <paramref name="controller"/> to the player's own device. </summary>
        public bool TryGetInput(BotKind kind, AvatarController controller, out AvatarInput input)
        {
            if (kind == BotKind.None)
            {
                input = AvatarInput.None;
                return false;
            }

            if (Time.frameCount == _tickedFrame && kind == _tickedKind)
            {
                input = _cached;
                return _tickedDriven;
            }

            _tickedFrame = Time.frameCount;
            _tickedKind = kind;

            var driver = Resolve(kind);
            _cached = AvatarInput.None;
            _tickedDriven = driver != null && driver.TryGetInput(controller, out _cached);

            input = _cached;
            return _tickedDriven;
        }

        // WHAT A BOT MAY DO BEFORE THE RUN, and the whole of how this class knows about it. A kind
        // whose driver does not implement IBotPrebake costs one type check and returns immediately -
        // which is every kind but one, and will stay that way unless a bot genuinely needs the hook.
        //
        // RESOLVING HERE IS ALSO WHAT BUILDS THE DRIVER. A bake is the first thing that happens to a
        // warm bot, before any frame asks it for input, so this is the call that ends its laziness -
        // and a session that never picks it still allocates nothing.

        /// <summary> Gives <paramref name="kind"/> the chance to work something out before the level
        /// starts. Does nothing for a bot with nothing to prepare. </summary>
        public UniTask PrepareAsync(BotKind kind, IBotPrebakeHost host, CancellationToken token)
        {
            if (kind == BotKind.None) return UniTask.CompletedTask;

            return Resolve(kind) is IBotPrebake prebake
                ? prebake.PrepareAsync(host, token)
                : UniTask.CompletedTask;
        }

        public void Dispose()
        {
            _disposables.Dispose();
            foreach (var driver in _drivers.Values) driver?.Dispose();
            _drivers.Clear();
        }

        private IBotDriver Resolve(BotKind kind)
        {
            if (_drivers.TryGetValue(kind, out var existing)) return existing;

            var driver = CreateDriver(kind, _dependencies);
            if (driver == null)
                BHLogger.LogWarning<BotService>($"No driver for bot kind {kind}, the player keeps control");

            // Null is cached too, so a settings file carrying a kind nothing recognises warns once
            // rather than on every frame it is asked.
            _drivers[kind] = driver;
            return driver;
        }

        // ADDING A BOT IS THIS SWITCH AND NOTHING ELSE ABOVE IT - the enum member, a driver, one arm
        // here. Both launch pickers, every avatar service and the corpus harness already speak
        // BotKind. (The editor's preview-player row is a bool rather than a picker and stays one -
        // see EditorPlayerSettings for why that screen has one correct answer.)
        //
        // IT IS STATIC, AND THAT IS WHAT MAKES THE MAPPING CHECKABLE. Which kind becomes which driver
        // depends on nothing but its arguments, so it can be asked in an edit-mode test rather than
        // only through a loaded level with a camera and a volume behind it - which is why the
        // dependencies travel as one value.
        //
        // AN UNKNOWN KIND YIELDS TO THE PLAYER RATHER THAN THROWING, and null is how it says so. A
        // settings file is a file a player can edit, and the failure that matters is the one where a
        // number nobody recognises takes the avatar away from the person holding the controller - so
        // every failure here degrades towards the player's own hands, never away from them. None maps
        // to null for the same reason, even though TryGetInput answers it before it gets this far.

        /// <summary> The driver <paramref name="kind"/> is played by, or null when nobody plays it. </summary>
        internal static IBotDriver CreateDriver(BotKind kind, in BotDependencies dependencies)
            => kind switch
            {
                BotKind.Reflex => new ReflexBotDriver(dependencies.GameData, dependencies.PlayData,
                    dependencies.PlayerService, dependencies.Player, dependencies.PlayerSettings,
                    dependencies.ReflexSettings, dependencies.AvatarSettings),
                BotKind.Warm => new WarmBotDriver(dependencies.GameData, dependencies.PlayData,
                    dependencies.PlayerService, dependencies.Player, dependencies.PlayerSettings,
                    dependencies.WarmSettings, dependencies.AvatarSettings,
                    dependencies.GameSettings),
                _ => null,
            };
    }
}
