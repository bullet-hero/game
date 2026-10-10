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
    // The one place that knows there is more than one bot; it lives here because a driver's validity
    // is decided by PlayData and PlayerService's lifecycle. Owns the per-frame cache (a driver is
    // ticked once per frame), the subscriptions and lazy construction: Docs/Bots/README.md section 4.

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
            WarmBotSettings warmSettings, AvatarSettings avatarSettings)
        {
            _dependencies = new BotDependencies(gameData, playData, playerService, player,
                playerSettings, reflexSettings, warmSettings, avatarSettings);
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

        // Resolving here is what builds a warm driver, before any frame asks it for input. Kinds
        // without IBotPrebake cost one type check.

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

        // Adding a bot is this switch and nothing else above it. Static: the mapping is testable.
        // An unknown kind and None yield null - degrade towards the player's hands, never away.

        /// <summary> The driver <paramref name="kind"/> is played by, or null when nobody plays it. </summary>
        internal static IBotDriver CreateDriver(BotKind kind, in BotDependencies dependencies)
            => kind switch
            {
                BotKind.Reflex => new ReflexBotDriver(dependencies.GameData, dependencies.PlayData,
                    dependencies.PlayerService, dependencies.Player, dependencies.PlayerSettings,
                    dependencies.ReflexSettings, dependencies.AvatarSettings),
                BotKind.Warm => new WarmBotDriver(dependencies.GameData, dependencies.PlayData,
                    dependencies.PlayerService, dependencies.Player, dependencies.PlayerSettings,
                    dependencies.WarmSettings, dependencies.AvatarSettings),
                _ => null,
            };
    }
}
