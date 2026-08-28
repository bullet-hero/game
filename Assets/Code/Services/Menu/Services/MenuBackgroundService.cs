using System;
using BH.SDK.Models.Enums.Settings;
using BH.Services.Shared;
using VContainer.Unity;

namespace BH.Services.Menu.Services
{
    // RE-READ EVERY TICK, NOT RESOLVED ONCE WHEN THE SCOPE IS BUILT, and the reason is that Settings
    // is opened FROM the menu: a mode picked in the dropdown has to land while the dropdown is still
    // on screen, not on the next entry into this screen. That is the same shape SafeAreaService uses,
    // and it costs one enum comparison a frame - the swap is what costs, and it only happens on a
    // change.
    //
    // The backgrounds themselves are scope-lifetime singletons this service switches rather than
    // instances it creates: see IMenuBackground for why. It disposes them on the way out even though
    // VContainer would too, because a background that is currently live has content in the level
    // state and Deactivate is what takes it out; BaseInframeService.Dispose is idempotent precisely
    // so both owners can act without the second one corrupting the id pool.

    /// <summary>
    /// Keeps the live menu background in step with <see cref="InterfaceSettings.MenuBackground"/>.
    /// </summary>
    public class MenuBackgroundService : IInitializable, ITickable, IDisposable
    {
        private readonly GameData _gameData;
        private readonly BackgroundShapesService _shapes;
        private readonly BackgroundBotService _bot;

        private IMenuBackground _current;
        private MenuBackgroundKind _live;
        private bool _disposed;

        public MenuBackgroundService(GameData gameData, BackgroundShapesService shapes,
            BackgroundBotService bot)
        {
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

        private MenuBackgroundKind Selected => _gameData.Settings.Interface.MenuBackground;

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