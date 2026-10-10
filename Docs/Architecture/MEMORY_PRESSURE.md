# Memory pressure

`LowMemoryService` (Services.Root) answers `Application.lowMemory`, the only notice Android
(`onTrimMemory`) and iOS (jetsam pressure) give an app before the kernel decides. On iOS there is no
second warning: the next step is the process being killed.

## App-wide, and it only broadcasts

What has to be dropped lives in the screen scopes (the editor's operation history, its waveform cache,
a level's decoded audio). Root sits BELOW them and `EditorScope` may not even exist, so the service owns
the engine-level half and hands the rest out as an event, the same inversion every other Root service
uses to reach upward.

## The order is load bearing

Subscribers, then GC, then `UnloadUnusedAssets`. `UnloadUnusedAssets` frees only assets no live managed
object still points at, so running it before the collection walks a heap full of dead wrappers and
frees almost nothing - and it is the expensive half, so it must not be paid twice.

## Two gates

- **Debounced.** Android fires `onTrimMemory` repeatedly while pressure lasts and `UnloadUnusedAssets`
  is a stall of hundreds of milliseconds on a phone. The first warning in a window is answered in full,
  the rest are counted and dropped.
- **Never inside a running level.** A September 2026 device capture caught two sweeps mid-level: 715 ms
  in `GarbageCollectAssetsProfile` and 163 ms in `GC.Collect` - a 735 ms frame and a 523 ms frame in
  33 s of play. The audio keeps running while the frame does not, so the run is lost whatever the memory
  situation was. The warning is HELD and answered the moment playback stops (a screen change or a pause,
  where a stall is already expected).

The held warning is answered from `Tick`, not from a `PlayerService` event: the gate also opens on a
pause, a seek that clears `playLevel` and a screen swap, each of which would be a subscription reaching
upward out of a layer that has none. The rule is one static function (`FullscreenToggleService.Next` has
the same shape), re-asking BOTH gates when the level ends: a sweep nine seconds ago is still too recent
however long the run lasted.

**The cost is explicit.** Under genuine pressure the process can now be killed during a level, where
answering might have talked the OS out of it. The trade is a certain broken run against an uncertain
kill; the fix for the pressure itself is to need less memory, not to sweep more.
