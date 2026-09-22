using System;
using BH.Services.Root.Models;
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
    //
    // AND IT NEVER SWEEPS INSIDE A RUNNING LEVEL, which is the second gate and the more expensive
    // decision of the two. A September 2026 device capture caught two of these mid-level: 715 ms in
    // GarbageCollectAssetsProfile and 163 ms in GC.Collect, one 735 ms frame and one 523 ms frame in
    // thirty-three seconds of play. A rhythm level cannot absorb that - the audio keeps running
    // while the frame does not, so the run is lost whatever the memory situation was, and the player
    // reads it as the game breaking rather than as the phone being full. The warning is HELD instead
    // and answered the moment playback stops, which on every path is a screen change or a pause -
    // both moments where a stall is already expected.
    //
    // THE COST OF THAT IS EXPLICIT AND IS NOT SMALL: under genuine pressure the process can now be
    // killed during a level, where answering the warning might have talked the OS out of it. That is
    // the trade being made - a certain broken run against an uncertain kill - and the right fix for
    // the underlying pressure is to need less memory, not to sweep more.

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

        // Static and argument-taking rather than reading the clock and the playhead itself, so both
        // gates are one rule that can be exercised without a running player - the shape
        // FullscreenToggleService.Next uses for the same reason. ONE rule rather than two, because a
        // warning held through a level has to re-ask both questions when the level ends: a sweep
        // that happened nine seconds ago is still too recent, however long the run lasted.

        /// <summary> Whether a warning being considered at <paramref name="now"/> gets a full sweep:
        /// never while a level is playing, and never inside the debounce window of the last one.
        /// </summary>
        public static bool ShouldSweep(float lastSweepTime, float now, bool levelPlaying)
            => !levelPlaying && now - lastSweepTime >= MinSecondsBetweenSweeps;

        // A held warning is answered from the tick rather than from a PlayerService event, because
        // "the level stopped" is not the only way the gate opens - a pause, a seek that clears
        // playLevel and a screen swap all do, and each would be a separate subscription reaching
        // upward out of a layer that deliberately has none. One bool compared per frame is cheaper
        // than any of them.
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