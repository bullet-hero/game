using System;
using BH.Services.Root.Models;
using BH.Shared.Logging;
using UniRx;
using UnityEngine;
using VContainer.Unity;

namespace BH.Services.Root.Services
{
    // Answers Application.lowMemory: subscribers, then GC, then UnloadUnusedAssets (that order is load
    // bearing), debounced, and held while a level runs. Docs/Architecture/MEMORY_PRESSURE.md.

    /// <summary>
    /// Answers the platform's low-memory warning: tells every screen to drop what it can, then makes
    /// the engine hand the memory back - never while a level is playing.
    /// </summary>
    public class LowMemoryService : IInitializable, ITickable, IDisposable
    {
        // Long enough that a storm collapses to one sweep and short enough that a genuine second
        // wave - a level loaded while the first warning was still being answered - is not ignored.
        private const float MinSecondsBetweenSweeps = 10f;

        private readonly Subject<Unit> _triggered = new();
        private readonly PlayData _playData;

        private float _lastSweepTime = float.NegativeInfinity;
        private bool _subscribed;
        private bool _pending;

        public LowMemoryService(PlayData playData) => _playData = playData;

        /// <summary> Fires when the platform says memory is short, before anything is collected.
        /// A subscriber's job is to drop caches it can rebuild - it must not block. </summary>
        public IObservable<Unit> Triggered => _triggered;

        /// <summary> How many warnings arrived this session, answered or debounced away. </summary>
        public int WarningCount { get; private set; }

        /// <summary> How many of them were answered with a full sweep. </summary>
        public int SweepCount { get; private set; }

        /// <summary> Whether a warning is still waiting to be answered - held because a level is
        /// playing, or because the last sweep is still inside its debounce window. </summary>
        public bool Pending => _pending;

        public void Initialize()
        {
            Application.lowMemory += OnLowMemory;
            _subscribed = true;
        }

        public void Dispose()
        {
            if (_subscribed) Application.lowMemory -= OnLowMemory;
            _subscribed = false;

            _triggered.OnCompleted();
            _triggered.Dispose();
        }

        // Static so both gates are one rule testable without a player, re-asked when a held warning ends.

        /// <summary> Whether a warning being considered at <paramref name="now"/> gets a full sweep:
        /// never while a level is playing, and never inside the debounce window of the last one.
        /// </summary>
        public static bool ShouldSweep(float lastSweepTime, float now, bool levelPlaying)
            => !levelPlaying && now - lastSweepTime >= MinSecondsBetweenSweeps;

        // A held warning is answered from the tick: the gate opens by pause, seek or screen swap too, and a
        // subscription for each would reach upward out of a layer that has none.
        public void Tick()
        {
            if (!_pending) return;
            TryAnswer();
        }

        /// <summary> Drops caches and collects, whatever the platform has or has not said. The
        /// debounce does not apply - a caller asking for this has its own reason. </summary>
        public void Sweep()
        {
            _lastSweepTime = Time.realtimeSinceStartup;
            SweepCount++;

            var before = GC.GetTotalMemory(false);

            _triggered.OnNext(Unit.Default);

            GC.Collect();
            Resources.UnloadUnusedAssets();

            var after = GC.GetTotalMemory(false);
            BHLogger.Log<LowMemoryService>(
                $"Low memory sweep #{SweepCount}: managed {before / 1048576} MB -> {after / 1048576} MB");
        }

        private void OnLowMemory()
        {
            WarningCount++;
            BHLogger.LogWarning<LowMemoryService>($"Low memory warning #{WarningCount}");

            // Held rather than dropped, which is the one behavioural difference from the debounce
            // alone: a warning that arrives inside a level has to survive the level, or the pressure
            // the OS reported would be answered by nothing at all.
            _pending = true;
            if (TryAnswer()) return;

            BHLogger.LogWarning<LowMemoryService>(
                $"Low memory warning #{WarningCount} held - level playing or inside the debounce window");
        }

        private bool TryAnswer()
        {
            if (!ShouldSweep(_lastSweepTime, Time.realtimeSinceStartup, _playData.LevelPlaying))
                return false;

            _pending = false;
            Sweep();
            return true;
        }
    }
}