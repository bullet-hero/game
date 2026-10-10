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
    // The half that knows both sides: SimpleUITK cannot see BH.Shared, so `View` offers two callbacks filled
    // here. The whole type is behind the gate (release: empty class, hooks stay null). Installed on
    // BeforeSceneLoad; assigning twice is harmless with domain reload disabled.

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