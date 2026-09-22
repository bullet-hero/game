using System;
using BH.Shared.Logging;
using UniRx;
using UnityEngine;
using VContainer.Unity;

namespace BH.Services.Root.Services
{
    // THE ONE WARNING THE OS EVER GIVES, AND NOTHING WAS LISTENING. `Application.lowMemory` is the
    // only notice Android and iOS hand an app before the kernel decides for it: Android's
    // onTrimMemory and iOS's jetsam pressure notification both arrive here. On iOS there is no
    // second warning - the next step is the process being killed - so an app that ignores it has
    // exactly one strategy for running out of memory, which is to die.
    //
    // WHY IT IS APP-WIDE AND WHY IT ONLY BROADCASTS. What has to be dropped under pressure lives in
    // the screen scopes: the editor's operation history, its waveform cache, a level's decoded
    // audio. Root cannot name any of them (it is BELOW them, and EditorScope is a child that may not
    // even exist), so this owns the engine-level half - the part no screen can do twice - and hands
    // the rest out as an event, the same inversion every other Root service uses to reach upward.
    // A subscriber drops what it can; this then makes the drop actually give memory back.
    //
    // ORDER IS LOAD BEARING: subscribers, then GC, then UnloadUnusedAssets. UnloadUnusedAssets frees
    // only assets no live managed object still points at, so running it before the collection would
    // walk a heap still full of dead wrappers and free almost nothing - and it is the expensive half,
    // so it must not be paid twice.
    //
    // DEBOUNCED, BECAUSE THE CALLBACK ARRIVES IN STORMS. Android fires onTrimMemory repeatedly while
    // pressure lasts, and UnloadUnusedAssets is a stall measured in hundreds of milliseconds on a
    // phone - answering every one of them turns a memory warning into a hang, which is the failure
    // the player actually notices. The first one in a window is answered in full and the rest are
    // counted and dropped.

    /// <summary>
    /// Answers the platform's low-memory warning: tells every screen to drop what it can, then makes
    /// the engine hand the memory back.
    /// </summary>
    public class LowMemoryService : IInitializable, IDisposable
    {
        // Long enough that a storm collapses to one sweep and short enough that a genuine second
        // wave - a level loaded while the first warning was still being answered - is not ignored.
        private const float MinSecondsBetweenSweeps = 10f;

        private readonly Subject<Unit> _triggered = new();

        private float _lastSweepTime = float.NegativeInfinity;
        private bool _subscribed;

        /// <summary> Fires when the platform says memory is short, before anything is collected.
        /// A subscriber's job is to drop caches it can rebuild - it must not block. </summary>
        public IObservable<Unit> Triggered => _triggered;

        /// <summary> How many warnings arrived this session, answered or debounced away. </summary>
        public int WarningCount { get; private set; }

        /// <summary> How many of them were answered with a full sweep. </summary>
        public int SweepCount { get; private set; }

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

        // Static and time-taking rather than reading the clock itself, so the debounce is a rule that
        // can be exercised without a running player - the shape FullscreenToggleService.Next uses for
        // the same reason.

        /// <summary> Whether a warning arriving at <paramref name="now"/> gets a full sweep. </summary>
        public static bool ShouldSweep(float lastSweepTime, float now)
            => now - lastSweepTime >= MinSecondsBetweenSweeps;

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

            var now = Time.realtimeSinceStartup;
            if (!ShouldSweep(_lastSweepTime, now))
            {
                BHLogger.LogWarning<LowMemoryService>(
                    $"Low memory warning #{WarningCount} - within the debounce window, no sweep");
                return;
            }

            BHLogger.LogWarning<LowMemoryService>($"Low memory warning #{WarningCount}");
            Sweep();
        }
    }
}
