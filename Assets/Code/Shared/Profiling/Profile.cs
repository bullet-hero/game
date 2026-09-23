using System.Diagnostics;
#if UNITY_EDITOR || BH_PROFILING
using System.Collections.Generic;
using Unity.Profiling;
#endif

namespace BH.Shared.Profiling
{
    // THE ONE CATALOG OF THIS PROJECT'S OWN PROFILER MARKERS. Everything lives in a single
    // ProfilerCategory ("Bullet Hero"), which is what makes the whole set selectable as a group in
    // the Profiler window and readable in one `get_counters` call over MCP - our markers never have
    // to be picked out of the engine's thousands by name.
    //
    // MARKERS ARE `static readonly`, CREATED ONCE AT STATIC INIT. Constructing a ProfilerMarker takes
    // a string and registers it with the profiler; doing that per call is the one way this API is
    // genuinely expensive, and it is the mistake this class exists to make impossible - a caller
    // never names a marker, it picks one.
    //
    // THE CLASS HAS TWO WHOLE BODIES rather than an `#if` inside each of twenty methods. The
    // signatures are duplicated, which is the cost; what it buys is that the disabled build is
    // readable at a glance as "every one of these does nothing", instead of twenty little fences
    // nobody can check by eye.
    //
    // TWO ATTRIBUTES, NOT ONE, on the paired helpers: `[Conditional]` is OR-ed across attributes, so
    // `[Conditional("BH_PROFILING"), Conditional("UNITY_EDITOR")]` emits the call when either symbol
    // is present and removes it otherwise. That is the compiler's guarantee rather than the
    // inliner's, and it is why linear code should prefer the pairs over the scope form.

    /// <summary> The lifecycle points a UI view is measured at. Mirrors SimpleUITK's own
    /// <c>ViewStage</c>, which this assembly cannot see - the bridge converts by ordinal. </summary>
    public enum ViewStage
    {
        Initialize,
        Show,
        Hide,
        Dispose,
    }

    /// <summary> What the on-screen readout shows. Zeroes when profiling is not compiled in. </summary>
    public readonly struct ProfileReadout
    {
        /// <summary> Milliseconds the whole simulation stage took, last frame. </summary>
        public readonly float SimulateMs;

        /// <summary> Milliseconds UI Toolkit spent walking its panels, last frame. </summary>
        public readonly float PanelUpdateMs;

        /// <summary> Elements the panel holds, as of the last census. </summary>
        public readonly int Elements;

        /// <summary> How many of those are inside hidden subtrees. </summary>
        public readonly int HiddenElements;

        public ProfileReadout(float simulateMs, float panelUpdateMs, int elements, int hiddenElements)
        {
            SimulateMs = simulateMs;
            PanelUpdateMs = panelUpdateMs;
            Elements = elements;
            HiddenElements = hiddenElements;
        }
    }

    /// <summary>
    /// This project's profiler markers. Scopes are used as <c>using var _ = Profile.Simulate();</c>;
    /// everything here compiles away outside the Editor and development builds.
    /// </summary>
    public static class Profile
    {
        // A CONSTANT RATHER THAN A RUNTIME CHECK, so a caller's `if (Profile.Available)` is folded
        // away with everything inside it - the overlay's whole profiling block costs a release build
        // nothing at all, not even the branch.
#if UNITY_EDITOR || BH_PROFILING
        /// <summary> Whether this build carries profiler instrumentation at all. </summary>
        public const bool Available = true;
#else
        /// <summary> Whether this build carries profiler instrumentation at all. </summary>
        public const bool Available = false;
#endif

#if UNITY_EDITOR || BH_PROFILING

        private static readonly ProfilerCategory Category = new("Bullet Hero");

        // ---- Core: the simulation pipeline, stage by stage (LevelPlayer.Simulate) ----

        private static readonly ProfilerMarker SimulateMarker = new(Category, "BH.Simulate");
        private static readonly ProfilerMarker BuildFrameMarker = new(Category, "BH.Simulate.BuildFrame");
        private static readonly ProfilerMarker RegrowMarker = new(Category, "BH.Simulate.Regrow");
        private static readonly ProfilerMarker ApplyEffectsMarker = new(Category, "BH.Simulate.ApplyEffects");
        private static readonly ProfilerMarker ApplyTextsMarker = new(Category, "BH.Simulate.ApplyTexts");
        private static readonly ProfilerMarker ApplyPostMarker = new(Category, "BH.Simulate.ApplyPostProcessing");
        private static readonly ProfilerMarker ApplyAudioMarker = new(Category, "BH.Simulate.ApplyAudio");
        private static readonly ProfilerMarker CollisionMarker = new(Category, "BH.Simulate.Collision");

        // ---- Core: the synchronous waits, which is where the main thread actually stalls ----

        private static readonly ProfilerMarker EffectJobsMarker = new(Category, "BH.Jobs.Effects");
        private static readonly ProfilerMarker TextJobsMarker = new(Category, "BH.Jobs.Texts");
        private static readonly ProfilerMarker OverlapJobsMarker = new(Category, "BH.Jobs.Overlap");
        private static readonly ProfilerMarker RenderInstancesMarker = new(Category, "BH.Jobs.RenderInstances");

        // ---- UI ----

        // ---- Camera: the letterbox rect, which is a SIZE that moves ----

        // THESE TWO OPEN AND CLOSE IN THE SAME BREATH, and the duration they report is meaningless
        // on purpose. What is being recorded is WHICH FRAME the letterbox moved in and WHICH WAY -
        // a question no duration answers, and one the profiler has no other way to ask, since
        // `camera.rect` is engine state that leaves no sample of its own. A zero-length sample still
        // lands in the frame, so `framesPresent` over a capture counts exactly the frames that
        // changed, and the two markers separate the directions without a second pass.
        private static readonly ProfilerMarker CameraRectGrowMarker = new(Category, "BH.Camera.RectGrow");
        private static readonly ProfilerMarker CameraRectShrinkMarker = new(Category, "BH.Camera.RectShrink");

        private static readonly ProfilerMarker CameraAspectMoveMarker = new(Category, "BH.Camera.AspectMove");

        private static readonly ProfilerMarker CensusMarker = new(Category, "BH.UI.PanelCensus");
        private static readonly ProfilerMarker TimelineRedrawMarker = new(Category, "BH.UI.TimelineRedraw");
        private static readonly ProfilerMarker HierarchyRebuildMarker = new(Category, "BH.UI.HierarchyRebuild");
        private static readonly ProfilerMarker InspectorRebindMarker = new(Category, "BH.UI.InspectorRebind");

        // Built on demand and kept for the session: a view's marker needs its NAME, and there are
        // 190-odd of them, so the alternative is either a string built on every show or a field on
        // every view. The lookup happens on Show/Hide/Initialize - events that happen a handful of
        // times per view per session, never per frame - so a dictionary hit is far below the noise.
        private static readonly Dictionary<(string, ViewStage), ProfilerMarker> ViewMarkers = new(256);

        public static ProfileScope Simulate() => new(SimulateMarker);
        public static ProfileScope BuildFrame() => new(BuildFrameMarker);
        public static ProfileScope Regrow() => new(RegrowMarker);
        public static ProfileScope ApplyEffects() => new(ApplyEffectsMarker);
        public static ProfileScope ApplyTexts() => new(ApplyTextsMarker);
        public static ProfileScope ApplyPostProcessing() => new(ApplyPostMarker);
        public static ProfileScope ApplyAudio() => new(ApplyAudioMarker);
        public static ProfileScope Collision() => new(CollisionMarker);

        public static ProfileScope EffectJobs() => new(EffectJobsMarker);
        public static ProfileScope TextJobs() => new(TextJobsMarker);
        public static ProfileScope OverlapJobs() => new(OverlapJobsMarker);
        public static ProfileScope RenderInstances() => new(RenderInstancesMarker);

        public static ProfileScope TimelineRedraw() => new(TimelineRedrawMarker);
        public static ProfileScope HierarchyRebuild() => new(HierarchyRebuildMarker);
        public static ProfileScope InspectorRebind() => new(InspectorRebindMarker);

        public static ProfileScope View(string viewName, ViewStage stage)
        {
            var key = (viewName, stage);
            if (!ViewMarkers.TryGetValue(key, out var marker))
            {
                marker = new ProfilerMarker(Category, "BH.View." + stage + " " + viewName);
                ViewMarkers[key] = marker;
            }

            return new ProfileScope(marker);
        }

        [Conditional("BH_PROFILING"), Conditional("UNITY_EDITOR")]
        public static void BeginCensus() => CensusMarker.Begin();

        [Conditional("BH_PROFILING"), Conditional("UNITY_EDITOR")]
        public static void EndCensus() => CensusMarker.End();

        // THE PAIRED FORM EXISTS FOR THE VIEW BRIDGE AND FOR NOTHING ELSE. `SimpleUITK` cannot see
        // this assembly (its asmdef references nothing), so it exposes two callbacks and the bridge
        // fills them - and a callback cannot hand a `using` back to its caller without boxing the
        // scope into an IDisposable on every show. The caller pairs these inside a try/finally, so
        // the balance the scope form guarantees is kept there instead.
        [Conditional("BH_PROFILING"), Conditional("UNITY_EDITOR")]
        public static void BeginView(string viewName, ViewStage stage) => Marker(viewName, stage).Begin();

        [Conditional("BH_PROFILING"), Conditional("UNITY_EDITOR")]
        public static void EndView(string viewName, ViewStage stage) => Marker(viewName, stage).End();

        // COUNTERS, NOT MARKERS, because what these carry is a SIZE rather than a duration - and the
        // size is what explains the duration nobody can attribute. UI Toolkit's per-frame panel walk
        // runs inside the engine, so no marker of ours can wrap it, while its cost is proportional to
        // exactly these numbers. As counters they appear in the Profiler window beside the frame
        // charts, land in a `.raw` capture from a phone, and come back through `get_counters` over
        // MCP like any built-in one - which is how this project measures anything at all.
        //
        // `ProfilerCounterValue` lives in Unity.Profiling.Core, a separate assembly; `Shared.asmdef`
        // references it for these three and nothing else.
        private static readonly ProfilerCounterValue<int> PanelElements =
            new(Category, "BH.UI.Elements", ProfilerMarkerDataUnit.Count);

        private static readonly ProfilerCounterValue<int> PanelHiddenElements =
            new(Category, "BH.UI.HiddenElements", ProfilerMarkerDataUnit.Count);

        private static readonly ProfilerCounterValue<int> PanelDetachedViews =
            new(Category, "BH.UI.DetachedViews", ProfilerMarkerDataUnit.Count);

        [Conditional("BH_PROFILING"), Conditional("UNITY_EDITOR")]
        public static void ReportPanelCensus(int elements, int hiddenElements, int detachedViews)
        {
            PanelElements.Value = elements;
            PanelHiddenElements.Value = hiddenElements;
            PanelDetachedViews.Value = detachedViews;
        }

        private static readonly ProfilerCounterValue<int> CameraRectWidth =
            new(Category, "BH.Camera.RectWidth", ProfilerMarkerDataUnit.Count);

        private static readonly ProfilerCounterValue<int> CameraRectHeight =
            new(Category, "BH.Camera.RectHeight", ProfilerMarkerDataUnit.Count);

        private static readonly ProfilerCounterValue<int> CameraRectAreaDelta =
            new(Category, "BH.Camera.RectAreaDelta", ProfilerMarkerDataUnit.Count);

        // WRITTEN EVERY FRAME, INCLUDING THE FRAMES NOTHING MOVED, and that is the difference
        // between a chart and a staircase: a counter holds its last value until it is reassigned, so
        // one written only on a change would read as though the letterbox were still moving for
        // every frame after it stopped. The DELTA is what resets to zero, which is what makes "the
        // frame the rect moved" a value rather than an inference.
        //
        // AREA RATHER THAN A DIMENSION, because the letterbox moves on whichever axis the aspect
        // asks for - top/bottom bars on one side of the comparison, left/right on the other - and a
        // single signed number covers both without the reader having to know which case they are in.

        /// <summary> Records the camera's letterbox rect in whole pixels. Pass the rect being
        /// applied and the one applied last frame; a first application passes zeroes. </summary>
        [Conditional("BH_PROFILING"), Conditional("UNITY_EDITOR")]
        public static void ReportCameraRect(int width, int height, int previousWidth, int previousHeight)
        {
            CameraRectWidth.Value = width;
            CameraRectHeight.Value = height;

            var area = width * height;
            var previousArea = previousWidth * previousHeight;
            var delta = area - previousArea;

            CameraRectAreaDelta.Value = delta;
            if (delta == 0) return;

            // Begin and End with nothing between them - see the note on the markers themselves.
            if (delta > 0)
            {
                CameraRectGrowMarker.Begin();
                CameraRectGrowMarker.End();
            }
            else
            {
                CameraRectShrinkMarker.Begin();
                CameraRectShrinkMarker.End();
            }
        }

        private static readonly ProfilerCounterValue<int> CameraAspect =
            new(Category, "BH.Camera.Aspect", ProfilerMarkerDataUnit.Count);

        // KEYED ON THE AUTHORED ASPECT, WHICH IS WHY IT IS NOT `ReportCameraRect`. The rect markers
        // answer "did the viewport's pixel size move", and that question stops being askable the
        // moment the letterbox stops being a viewport - which is exactly the change they were added
        // to justify. This one answers "is the level animating its aspect right now", which is true
        // of the content regardless of how the letterbox is implemented, so the before and the after
        // can be grouped by the same marker and compared.
        //
        // The counter is the aspect times 10000 because `ProfilerCounterValue` is an integer channel
        // here; four digits is far finer than any aspect an author can author, and a float channel
        // would buy nothing but a second unit to remember.

        /// <summary> Records the aspect the camera is being driven at, and marks the frame when it
        /// differs from the previous one. Pass the same value every frame, moving or not. </summary>
        [Conditional("BH_PROFILING"), Conditional("UNITY_EDITOR")]
        public static void ReportCameraAspect(float aspect)
        {
            var scaled = (int)(aspect * 10000f);
            if (scaled == CameraAspect.Value) return;

            CameraAspect.Value = scaled;

            // Begin and End with nothing between them - see the note on the markers themselves.
            CameraAspectMoveMarker.Begin();
            CameraAspectMoveMarker.End();
        }

        // THE READOUT SIDE, and it reads the SAME markers the Profiler window does - which is the
        // point: an overlay fed by its own private timers would be a second answer, free to disagree
        // with the window and with a `.raw` capture. It reads one engine marker too,
        // `UIElementsRuntimeUtilityNative.UpdatePanels`, because that is where UI Toolkit's per-frame
        // panel walk actually happens and no marker of ours can wrap it.
        //
        // RECORDERS ARE OPENED ONCE AND KEPT. Creating one resolves a marker by name, so doing it per
        // sample would cost more than what it measures.
        private const string UpdatePanelsMarker =
            "UnityEngine.UIElementsModule.dll!UnityEngine.UIElements::UIElementsRuntimeUtilityNative.UpdatePanels() [Invoke]";

        private static ProfilerRecorder _simulateRecorder;
        private static ProfilerRecorder _panelUpdateRecorder;
        private static bool _recordersStarted;

        // A RECORDER READS NOTHING WHILE THE PROFILER IS OFF, and off is the ordinary state in a
        // player - so turning the block on turns the profiler on. That has a cost, which is why the
        // block is off by default and says so in its own tooltip; a diagnostics readout that shows
        // zeroes on the device it was built for would be worse.
        public static void EnsureRunning()
        {
            if (!UnityEngine.Profiling.Profiler.enabled)
                UnityEngine.Profiling.Profiler.enabled = true;

            if (_recordersStarted) return;
            _recordersStarted = true;

            _simulateRecorder = ProfilerRecorder.StartNew(SimulateMarker, 1);
            _panelUpdateRecorder = StartByName(UpdatePanelsMarker);
        }

        /// <summary> The numbers the overlay draws. False when this build has no instrumentation. </summary>
        public static bool TrySampleReadout(out ProfileReadout readout)
        {
            readout = new ProfileReadout(
                ToMilliseconds(_simulateRecorder),
                ToMilliseconds(_panelUpdateRecorder),
                PanelElements.Value,
                PanelHiddenElements.Value);
            return true;
        }

        private static float ToMilliseconds(ProfilerRecorder recorder)
            => recorder.Valid ? (float)(recorder.LastValue / 1e6d) : 0f;

        // Resolved off the available handles rather than by category: an engine marker's category is
        // not one this project can name, and a wrong ProfilerCategory silently yields an invalid
        // recorder that reads zero forever.
        private static ProfilerRecorder StartByName(string name)
        {
            var handles = new List<Unity.Profiling.LowLevel.Unsafe.ProfilerRecorderHandle>(2048);
            Unity.Profiling.LowLevel.Unsafe.ProfilerRecorderHandle.GetAvailable(handles);

            foreach (var handle in handles)
            {
                if (!handle.Valid) continue;
                if (Unity.Profiling.LowLevel.Unsafe.ProfilerRecorderHandle.GetDescription(handle).Name != name)
                    continue;

                var recorder = new ProfilerRecorder(handle);
                recorder.Start();
                return recorder;
            }

            return default;
        }

        private static ProfilerMarker Marker(string viewName, ViewStage stage)
        {
            var key = (viewName, stage);
            if (ViewMarkers.TryGetValue(key, out var marker)) return marker;

            marker = new ProfilerMarker(Category, "BH.View." + stage + " " + viewName);
            ViewMarkers[key] = marker;
            return marker;
        }

#else
        public static ProfileScope Simulate() => default;
        public static ProfileScope BuildFrame() => default;
        public static ProfileScope Regrow() => default;
        public static ProfileScope ApplyEffects() => default;
        public static ProfileScope ApplyTexts() => default;
        public static ProfileScope ApplyPostProcessing() => default;
        public static ProfileScope ApplyAudio() => default;
        public static ProfileScope Collision() => default;

        public static ProfileScope EffectJobs() => default;
        public static ProfileScope TextJobs() => default;
        public static ProfileScope OverlapJobs() => default;
        public static ProfileScope RenderInstances() => default;

        public static ProfileScope TimelineRedraw() => default;
        public static ProfileScope HierarchyRebuild() => default;
        public static ProfileScope InspectorRebind() => default;

        public static ProfileScope View(string viewName, ViewStage stage) => default;

        [Conditional("BH_PROFILING"), Conditional("UNITY_EDITOR")]
        public static void BeginCensus()
        {
        }

        [Conditional("BH_PROFILING"), Conditional("UNITY_EDITOR")]
        public static void EndCensus()
        {
        }

        [Conditional("BH_PROFILING"), Conditional("UNITY_EDITOR")]
        public static void BeginView(string viewName, ViewStage stage)
        {
        }

        [Conditional("BH_PROFILING"), Conditional("UNITY_EDITOR")]
        public static void EndView(string viewName, ViewStage stage)
        {
        }

        [Conditional("BH_PROFILING"), Conditional("UNITY_EDITOR")]
        public static void ReportPanelCensus(int elements, int hiddenElements, int detachedViews)
        {
        }

        [Conditional("BH_PROFILING"), Conditional("UNITY_EDITOR")]
        public static void ReportCameraRect(int width, int height, int previousWidth, int previousHeight)
        {
        }

        [Conditional("BH_PROFILING"), Conditional("UNITY_EDITOR")]
        public static void ReportCameraAspect(float aspect)
        {
        }

        // NOT `[Conditional]`, unlike everything above it: these two are the READ side, and a caller
        // needs an answer rather than a call that vanishes. `TrySampleReadout` returning false is
        // that answer, and `Available` being a const is what lets the caller's whole block fold away.
        public static void EnsureRunning()
        {
        }

        /// <summary> The numbers the overlay draws. False when this build has no instrumentation. </summary>
        public static bool TrySampleReadout(out ProfileReadout readout)
        {
            readout = default;
            return false;
        }

#endif
    }
}