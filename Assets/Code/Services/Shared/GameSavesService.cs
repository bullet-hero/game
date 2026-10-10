using System;
using BH.Core.Services;
using UniRx;

namespace BH.Services.Shared
{
    /// <summary> Why the game's own saves are suppressed. Flags, since more than one can hold at once. </summary>
    [Flags]
    public enum GameSavesSuppression
    {
        None = 0,

        /// <summary> `--suppress-game-saves` was given. Nothing in the game can lift it. </summary>
        LaunchArgument = 1 << 0,

        /// <summary> `settings.json` or the global statistics file is from a newer build, and writing
        /// over it would destroy it. Lifted only by the player choosing "Overwrite data". </summary>
        NewerFiles = 1 << 1,

        /// <summary> The player turned it on in Settings → Other. </summary>
        Manual = 1 << 2,
    }

    // THE MODE IS NEVER PERSISTED: a switch stored in settings.json lives in the file it stops being written,
    // so it could only be turned on. Every launch starts off. Gated: settings.json and StatisticsStore's two
    // flushes; editor autosave and backups carry their own switch. Docs/Architecture/FILE_IO.md

    /// <summary> Whether the game writes its own saves - settings and statistics - this session. </summary>
    public class GameSavesService : IDisposable
    {
        private readonly FileLoaderService _fileLoader;
        private readonly Subject<bool> _suppressedChanged = new();

        /// <summary> Every reason currently holding the mode on. </summary>
        public GameSavesSuppression Reasons { get; private set; }

        /// <summary> True while the game writes none of its own saves. </summary>
        public bool Suppressed => Reasons != GameSavesSuppression.None;

        /// <summary> True when the launch argument set it, which nothing in the game may lift. </summary>
        public bool ForcedByLaunchArgument => (Reasons & GameSavesSuppression.LaunchArgument) != 0;

        /// <summary> True while a newer settings or global statistics file is on disk. </summary>
        public bool HasNewerFiles => (Reasons & GameSavesSuppression.NewerFiles) != 0;

        /// <summary> Fires with <see cref="Suppressed"/> whenever it changes. </summary>
        public IObservable<bool> SuppressedChanged => _suppressedChanged;

        public GameSavesService(FileLoaderService fileLoader)
        {
            _fileLoader = fileLoader;
        }

        /// <summary> Adds a reason. </summary>
        public void Add(GameSavesSuppression reason) => Set(Reasons | reason);

        /// <summary> Lifts a reason. The launch argument cannot be lifted and is ignored here. </summary>
        public void Remove(GameSavesSuppression reason) => Set(Reasons & ~(reason & ~GameSavesSuppression.LaunchArgument));

        private void Set(GameSavesSuppression reasons)
        {
            var was = Suppressed;
            Reasons = reasons;
            _fileLoader.GameSavesSuppressed = Suppressed;

            if (was != Suppressed) _suppressedChanged.OnNext(Suppressed);
        }

        public void Dispose()
        {
            _suppressedChanged.Dispose();
        }
    }
}
