using BH.GamePlayer.Models;
using BH.Services.Root.Services;
using BH.Services.Shared;

namespace BH.Services.Game.Views
{
    // Shared by the pause and result windows. PlayerInfo is NOT cleared, unlike Back to Menu: it IS the
    // options being restored, and the reopening screen consumes it (GameData.TryTakeLaunchOptions).

    /// <summary> The "Back to Options" button shared by the pause and result windows. </summary>
    public static class BackToOptionsNavigation
    {
        /// <summary> Whether a run from <paramref name="source"/> has an options screen to go back to. </summary>
        public static bool IsOffered(LaunchSource source)
            => source == LaunchSource.Menu || source == LaunchSource.Editor;

        /// <summary> Leaves the run for the screen that launched it, asking it to reopen its options. </summary>
        public static void Go(GameData gameData, ScopeManager scopeManager)
        {
            var source = gameData.PlayerInfo.Initialized ? gameData.PlayerInfo.LaunchSource : LaunchSource.Unknown;
            if (!IsOffered(source)) return;

            gameData.RequestReturnToLaunchOptions();
            scopeManager.Load(source == LaunchSource.Editor ? "Editor" : "Menu");
        }
    }
}
