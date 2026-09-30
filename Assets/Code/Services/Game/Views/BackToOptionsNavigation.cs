using BH.GamePlayer.Models;
using BH.Services.Root.Services;
using BH.Services.Shared;

namespace BH.Services.Game.Views
{
    // BACK TO THE SCREEN THE RUN WAS LAUNCHED FROM, WITH THE OPTIONS IT WAS LAUNCHED WITH. The pause
    // window and the result window both offer it, so the rule lives once. PlayerInfo is deliberately
    // NOT cleared here, unlike Back to Menu: it IS the options being restored, and the screen that
    // reopens consumes it (GameData.TryTakeLaunchOptions) - the menu's LevelView, or the editor's Play
    // tab through EditorEntryPoint, whose round trip also reads LaunchSource.Editor off it.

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
