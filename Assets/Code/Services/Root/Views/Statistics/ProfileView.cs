using System;
using System.Globalization;
using BH.SDK.Models.Statistics;
using BH.Services.Root.Services;
using BH.Services.Shared.Statistics;
using BH.Shared.Localization;
using SimpleUITK;
using UnityEngine.UIElements;

namespace BH.Services.Root.Views.Statistics
{
    // THE ONLY PLACE THE PLAYER SEES THE WHOLE FILE. A tab rather than a screen of its own, because
    // it is read once in a while and belongs beside the other things about this device; unmanaged
    // (RegisterViewUnmanaged) for the same reason every Controls panel is, since Settings owns the
    // navigation and a Back press must reach Settings rather than this.
    //
    // READ-ONLY, and that is what makes it the simplest view in the project: it raises no
    // OnAnyChanged, writes no settings and takes no input. Push is called when Settings is shown,
    // which is the only moment the numbers can have moved since the last look.
    //
    // NOTHING IS RECOMPUTED HERE. Every number is read straight off GameStatistics; a screen that
    // derived one of them would be a second implementation of a rule that already exists in
    // StatisticsMath, and the two would eventually disagree.

    /// <summary> The Settings tab showing the device-wide statistics. </summary>
    public class ProfileView : View
    {
        private readonly StatisticsService _statistics;
        private readonly ILocalizedText _text;

        private readonly Label _firstPlayed;
        private readonly Label _lastPlayed;
        private readonly Label _launches;
        private readonly Label _appTime;

        private readonly Label _menuTime;
        private readonly Label _gameTime;
        private readonly Label _editorTime;
        private readonly Label _loadingTime;

        private readonly Label _attempts;
        private readonly Label _clears;
        private readonly Label _deaths;
        private readonly Label _hits;
        private readonly Label _levelsPlayed;
        private readonly Label _levelsCleared;
        private readonly Label _frames;

        private readonly Label _streakCurrent;
        private readonly Label _streakLongest;

        private readonly Label _dashes;
        private readonly Label _distance;

        private readonly Label _tutorialCompletions;
        private readonly Label _tutorialFirst;
        private readonly Label _tutorialLast;

        private readonly Label _levelsCreated;
        private readonly Label _levelsDeleted;
        private readonly Label _objects;
        private readonly Label _operations;
        private readonly Label _generators;
        private readonly Label _resources;

        private readonly Label _deviceKeyboard;
        private readonly Label _deviceTouch;
        private readonly Label _deviceGamepad;
        private readonly Label _deviceGyro;

        public ProfileView(StatisticsService statistics, ILocalizedText text, VisualElement root)
            : base(root)
        {
            _statistics = statistics;
            _text = text;

            _firstPlayed = root.Q<Label>("profile-first-played");
            _lastPlayed = root.Q<Label>("profile-last-played");
            _launches = root.Q<Label>("profile-launches");
            _appTime = root.Q<Label>("profile-app-time");

            _menuTime = root.Q<Label>("profile-menu-time");
            _gameTime = root.Q<Label>("profile-game-time");
            _editorTime = root.Q<Label>("profile-editor-time");
            _loadingTime = root.Q<Label>("profile-loading-time");

            _attempts = root.Q<Label>("profile-attempts");
            _clears = root.Q<Label>("profile-clears");
            _deaths = root.Q<Label>("profile-deaths");
            _hits = root.Q<Label>("profile-hits");
            _levelsPlayed = root.Q<Label>("profile-levels-played");
            _levelsCleared = root.Q<Label>("profile-levels-cleared");
            _frames = root.Q<Label>("profile-frames");

            _streakCurrent = root.Q<Label>("profile-streak-current");
            _streakLongest = root.Q<Label>("profile-streak-longest");

            _dashes = root.Q<Label>("profile-dashes");
            _distance = root.Q<Label>("profile-distance");

            _tutorialCompletions = root.Q<Label>("profile-tutorial-completions");
            _tutorialFirst = root.Q<Label>("profile-tutorial-first");
            _tutorialLast = root.Q<Label>("profile-tutorial-last");

            _levelsCreated = root.Q<Label>("profile-levels-created");
            _levelsDeleted = root.Q<Label>("profile-levels-deleted");
            _objects = root.Q<Label>("profile-objects");
            _operations = root.Q<Label>("profile-operations");
            _generators = root.Q<Label>("profile-generators");
            _resources = root.Q<Label>("profile-resources");

            _deviceKeyboard = root.Q<Label>("profile-device-keyboard");
            _deviceTouch = root.Q<Label>("profile-device-touch");
            _deviceGamepad = root.Q<Label>("profile-device-gamepad");
            _deviceGyro = root.Q<Label>("profile-device-gyro");
        }

        /// <summary> Reads the current numbers into the rows. </summary>
        public void Push()
        {
            var stats = _statistics.Global;

            PushAccount(stats.Profile);
            PushTime(stats.Screens);
            PushTotals(stats.Totals);
            PushStreaks(stats.Streaks);
            PushAvatar(stats.Avatar);
            PushTutorial(stats.Tutorial);
            PushEditor(stats.Editor);
            PushDevices(stats.Devices);
        }

        private void PushAccount(ProfileStatistics profile)
        {
            SetText(_firstPlayed, Date(profile.FirstPlayedUtc));
            SetText(_lastPlayed, Date(profile.LastPlayedUtc));
            SetText(_launches, Count(profile.AppLaunches));
            SetText(_appTime, StatisticsMath.FormatSeconds(profile.TotalAppSeconds));
        }

        private void PushTime(ScreenTimeStatistics screens)
        {
            SetText(_menuTime, StatisticsMath.FormatSeconds(screens.MenuSeconds));
            SetText(_gameTime, StatisticsMath.FormatSeconds(screens.GameSeconds));
            SetText(_editorTime, StatisticsMath.FormatSeconds(screens.EditorSeconds));
            SetText(_loadingTime, StatisticsMath.FormatSeconds(screens.LoadingSeconds));
        }

        private void PushTotals(TotalsStatistics totals)
        {
            SetText(_attempts, Count(totals.TotalAttempts));
            SetText(_clears, Count(totals.TotalClears));
            SetText(_deaths, Count(totals.TotalDeaths));
            SetText(_hits, Count(totals.TotalHits));
            SetText(_levelsPlayed, Count(totals.DistinctLevelsPlayed));
            SetText(_levelsCleared, Count(totals.DistinctLevelsCleared));
            SetText(_frames, Count(totals.TotalFramesSimulated));
        }

        private void PushStreaks(StreakStatistics streaks)
        {
            SetText(_streakCurrent, Count(streaks.CurrentClearStreak));
            SetText(_streakLongest, Count(streaks.LongestClearStreak));
        }

        private void PushAvatar(AvatarStatistics avatar)
        {
            SetText(_dashes, Count(avatar.TotalDashes));

            // World units, the space level content is authored in - so the number keeps meaning
            // something next to a level that is twenty units across. Nothing converts it to metres,
            // because a level has no metres.
            SetText(_distance, avatar.TotalDistanceMoved.ToString("0", CultureInfo.InvariantCulture));
        }

        private void PushTutorial(TutorialStatistics tutorial)
        {
            SetText(_tutorialCompletions, Count(tutorial.Completions));
            SetText(_tutorialFirst, Date(tutorial.FirstCompletedUtc));
            SetText(_tutorialLast, Date(tutorial.LastCompletedUtc));
        }

        private void PushEditor(EditorTotalsStatistics editor)
        {
            SetText(_levelsCreated, Count(editor.LevelsCreated));
            SetText(_levelsDeleted, Count(editor.LevelsDeleted));
            SetText(_objects, Count(editor.ObjectsCreated));
            SetText(_operations, Count(editor.OperationsExecuted));
            SetText(_generators, Count(editor.GeneratorsRun));
            SetText(_resources, Count(editor.TotalResources));
        }

        private void PushDevices(DeviceTimeStatistics devices)
        {
            SetText(_deviceKeyboard, StatisticsMath.FormatSeconds(devices.KeyboardMouseSeconds));
            SetText(_deviceTouch, StatisticsMath.FormatSeconds(devices.TouchscreenSeconds));
            SetText(_deviceGamepad, StatisticsMath.FormatSeconds(devices.GamepadSeconds));
            SetText(_deviceGyro, StatisticsMath.FormatSeconds(devices.DeviceGyroSeconds));
        }

        // A default timestamp is "this has not happened yet" rather than the first of January in
        // year one, which is what any date format would otherwise render it as.
        private string Date(DateTime value)
            => value == default
                ? _text.Get("settings_profile_never")
                : value.ToLocalTime().ToString("d", CultureInfo.CurrentCulture);

        // Counts use the PLAYER's culture, unlike every other number in this project: a thousands
        // separator is what makes six digits readable, and it is the one formatting decision where
        // the local convention is the right one rather than a source of inconsistency.
        private static string Count(long value) => value.ToString("N0", CultureInfo.CurrentCulture);

        private static void SetText(Label label, string value)
        {
            if (label != null) label.text = value;
        }
    }
}