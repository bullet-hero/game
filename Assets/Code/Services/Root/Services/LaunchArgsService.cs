using System.Collections.Generic;
using BH.Core.Models;
using BH.GamePlayer.Models;
using BH.Services.Shared.Launch;
using BH.Services.Shared.UI;
using BH.Shared.Logging;

namespace BH.Services.Root.Services
{
    // THE ARGUMENTS ARE READ ONCE, AT THE TOP OF THE APP, AND CONSUMED ONCE EACH. Both halves
    // matter. Reading once means a screen cannot see a different command line than the boot did;
    // consuming once is what keeps a deep link from firing again every time the player walks back
    // into the browser it landed them in - `--game --level x` must play that level on launch and
    // then leave the player alone with a menu that behaves normally.
    //
    // RESOLVING THE TARGET IS THE SCREEN'S JOB, NOT THE BOOT'S. Turning `--level <something>` into a
    // level means scanning every source, reading metadata and possibly asking for a passphrase, and
    // the two level browsers already do all three. So this holds the string and offers to match it
    // against whatever a browser has found so far; nothing here opens a file.

    /// <summary> What the command line asked for, and whether it has been acted on yet. </summary>
    public class LaunchArgsService
    {
        // The key ScopeManagerSettings binds the editor prefab to. A missing binding is not a
        // crash: ScopeManager.Boot falls back to its own key for anything it does not know.
        private const string EditorScopeKey = "Editor";

        /// <summary> The parsed command line. </summary>
        public LaunchArgs Args { get; }

        private string _pendingLevelTarget;
        private bool _pendingAutoPlay;
        private bool _pendingSettings;

        public LaunchArgsService()
        {
            Args = LaunchArgsParser.Parse(LaunchArgsResolver.Resolve());

            _pendingLevelTarget = Args.LevelTarget;
            _pendingAutoPlay = Args.AutoPlay;
            _pendingSettings = Args.Screen == LaunchScreen.Settings;

            Report();
        }

        // BHLogger rather than UserLogger, and that is not an oversight about visibility: this runs
        // while the container is still being built, before any screen exists, and the console a
        // player could read it in belongs to the editor. The player log is where a command line
        // that did nothing is diagnosed from.
        private void Report()
        {
            foreach (var line in Args.Diagnostics)
                BHLogger.LogWarning<LaunchArgsService>(line);

            if (Args.Screen == LaunchScreen.NotSpecified && !Args.HasLevelTarget && !Args.SuppressGameSaves &&
                !Args.CameraPath.HasValue && !Args.FrameStats) return;

            BHLogger.Log<LaunchArgsService>($"Launch arguments: screen {Args.Screen}" +
                                            (Args.HasLevelTarget ? $", level '{Args.LevelTarget}'" : string.Empty) +
                                            (Args.Tab.HasValue
                                                ? $", tab '{SettingsTabs.NameOf(Args.Tab.Value)}'"
                                                : string.Empty) +
                                            (Args.SuppressGameSaves ? ", game saves suppressed" : string.Empty) +
                                            (Args.CameraPath.HasValue ? $", camera path {Args.CameraPath.Value}" : string.Empty) +
                                            (Args.FrameStats ? ", frame stats on" : string.Empty));
        }

        /// <summary> The scope key to boot into, or null for the scope manager's own. </summary>
        public string BootScopeKey => Args.Screen == LaunchScreen.Editor ? EditorScopeKey : null;

        /// <summary> Whether a level was named and has not been opened yet. </summary>
        public bool HasPendingLevel => !string.IsNullOrEmpty(_pendingLevelTarget);

        // TAKES ON A MATCH AND ONLY ON A MATCH. A browser calls this on every scan update - the list
        // grows one level at a time - so a target that has not been found yet has to leave the
        // request standing rather than spend it.

        /// <summary> Finds the level the command line named among the ones a browser has found, and
        /// spends the request when it does. </summary>
        public bool TryTakeLevel(IReadOnlyList<LevelMetaInfo> levels, out LevelMetaInfo found)
        {
            found = default;
            if (!HasPendingLevel || levels == null) return false;

            for (var i = 0; i < levels.Count; i++)
            {
                var info = levels[i];
                if (info.IsNotValid()) continue;

                if (!LaunchTargetMatcher.Matches(info.Meta.LevelId.value, info.BaseLocation,
                        _pendingLevelTarget)) continue;

                found = info;
                _pendingLevelTarget = null;
                return true;
            }

            return false;
        }

        // SPENT LIKE EVERY OTHER REQUEST, for the reason the level target is: the menu is a screen
        // the player walks back INTO - out of the editor, out of a run - and a settings screen that
        // reopened itself every time would be a launch argument the player cannot get out from
        // under without quitting.

        /// <summary> Whether the menu should open the settings screen over itself, and on which page
        /// - null being the one it was last left on. Spends the request. </summary>
        public bool TryTakeSettings(out SettingsTab? tab)
        {
            tab = null;
            if (!_pendingSettings) return false;

            _pendingSettings = false;
            tab = Args.Tab;
            return true;
        }

        /// <summary> Whether the level just opened should start playing by itself. Spends the
        /// request. </summary>
        public bool TryTakeAutoPlay()
        {
            if (!_pendingAutoPlay) return false;

            _pendingAutoPlay = false;
            return true;
        }

        // A run started from a command line IS a menu run - it records statistics and resolves the
        // shipped reflex profile - because being able to start it without clicking does not make it
        // a different kind of run. See LaunchArgs.ToPlayerInfo.

        /// <summary> The launch `--game` asks for, with every absent option defaulted. </summary>
        public LevelPlayerInfo PlayerInfo => Args.ToPlayerInfo(LaunchSource.Menu);
    }
}