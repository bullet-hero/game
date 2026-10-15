using System;
using BH.SDK.Models.Enums.Settings;
using BH.Services.Root.Services;
using BH.Services.Shared;
using VContainer.Unity;

namespace BH.Services.Menu.Services
{
    // Re-read every tick, not resolved once: Settings opens FROM the menu, so a mode picked in the dropdown
    // must land while it is still on screen. It disposes the backgrounds too (BaseInframeService.Dispose
    // is idempotent, so both owners can act); a live one has content that Deactivate must take out.

    /// <summary>
    /// Keeps the live menu background in step with <see cref="InterfaceSettings.MenuBackground"/>.
    /// </summary>
    public class MenuBackgroundService : IInitializable, ITickable, IDisposable
    {
        private readonly GameData _gameData;
        private readonly BackgroundShapesService _shapes;
        private readonly BackgroundBotService _bot;
        private readonly DeviceBenchmarkService _benchmark;

        private IMenuBackground _current;
        private MenuBackgroundKind _live;
        private bool _disposed;

        public MenuBackgroundService(GameData gameData, BackgroundShapesService shapes,
            BackgroundBotService bot, DeviceBenchmarkService benchmark)
        {
            _benchmark = benchmark;
            _gameData = gameData;
            _shapes = shapes;
            _bot = bot;
        }

        /// <summary> Which background is drawing right now. </summary>
        public MenuBackgroundKind Live => _live;

        public void Initialize() => Apply(Selected);

        public void Tick()
        {
            if (_disposed) return;

            var selected = Selected;
            if (selected != _live) Apply(selected);

            _current?.Tick();
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            _current?.Deactivate();
            _current = null;

            _shapes.Dispose();
            _bot.Dispose();
        }

        // The device stress test plays its own levels in the one level slot, so the background yields it.
        private MenuBackgroundKind Selected => _benchmark.IsRunning
            ? MenuBackgroundKind.None
            : _gameData.Settings.Interface.MenuBackground;

        // Deactivate BEFORE activating the next one, always: both write into the same LevelState and
        // both claim inframe ids out of the same pool, so an overlap is two backgrounds on screen at
        // once and a pool asked for more than the menu ever needs.
        private void Apply(MenuBackgroundKind kind)
        {
            _current?.Deactivate();

            _current = Resolve(kind);
            _live = kind;

            _current?.Activate();
        }

        private IMenuBackground Resolve(MenuBackgroundKind kind) => kind switch
        {
            MenuBackgroundKind.Shapes => _shapes,
            MenuBackgroundKind.Bot => _bot,
            _ => null,
        };
    }
}