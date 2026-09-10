#if UNITY_EDITOR || BH_PROFILING
using BH.Shared.Profiling;
using SimpleUITK;
using UnityEngine;
// Aliased on both sides rather than one: `ViewStage` is declared in both namespaces on purpose
// (SimpleUITK cannot see BH.Shared, so it needs its own), and an unqualified mention here is
// therefore ambiguous. Naming both makes which side is meant impossible to misread.
using ProfilingViewStage = BH.Shared.Profiling.ViewStage;
using PluginViewStage = SimpleUITK.ViewStage;
#endif

namespace BH.Services.Shared.Profiling
{
    // THE HALF THAT KNOWS BOTH SIDES. `SimpleUITK` cannot see `BH.Shared` (its asmdef references
    // nothing, and a vendored UI plugin has no business depending on a game's layers), so `View`
    // offers two callbacks and this fills them in - the same inversion `SteamWorkshopSourceProvider`
    // and `NativeStorageProvider` make for the `Specifics` layer, and for the same reason.
    //
    // THE WHOLE TYPE IS BEHIND THE GATE. In a release build this file compiles to an empty class in
    // an empty namespace, `View.Began`/`Ended` stay null, and the plugin's own cost is the one null
    // check its StageScope makes. Nothing has to be unregistered or switched off.
    //
    // INSTALLED ON `BeforeSceneLoad`, before any scope builds a view, so the very first screen is
    // measured like every later one. Assigning twice is harmless, which matters with Enter Play Mode's
    // domain reload disabled - the statics survive a session and are simply overwritten by the next.

    /// <summary> Points SimpleUITK's view instrumentation hooks at this project's profiler markers. </summary>
    public static class ViewProfilingBridge
    {
#if UNITY_EDITOR || BH_PROFILING
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install()
        {
            ViewProfiling.Began = OnBegan;
            ViewProfiling.Ended = OnEnded;
        }

        // Converted by ORDINAL rather than by a switch, and the two enums are declared in the same
        // order for exactly that - SimpleUITK.ViewStage and BH.Shared.Profiling.ViewStage are the
        // same four members. A switch would be one more thing to keep in step by hand.
        private static void OnBegan(string viewName, PluginViewStage stage)
            => Profile.BeginView(viewName, (ProfilingViewStage)(int)stage);

        private static void OnEnded(string viewName, PluginViewStage stage)
            => Profile.EndView(viewName, (ProfilingViewStage)(int)stage);
#endif
    }
}