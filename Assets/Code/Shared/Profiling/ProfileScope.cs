using System;
#if UNITY_EDITOR || BH_PROFILING
using Unity.Profiling;
#endif

namespace BH.Shared.Profiling
{
    // The gate is UNITY_EDITOR || BH_PROFILING, and BH_PROFILING is never in Player Settings: only the
    // Debug build profiles define it, so a release build compiles every member to an empty struct.
    // A struct, not [Conditional], so an early return or throw cannot leave a marker open (PROFILING.md).

    /// <summary>
    /// A profiler sample that closes itself: <c>using var _ = Profile.Simulate();</c>. Compiles to
    /// nothing outside the Editor and development builds.
    /// </summary>
    public readonly struct ProfileScope : IDisposable
    {
#if UNITY_EDITOR || BH_PROFILING
        private readonly ProfilerMarker.AutoScope _scope;

        internal ProfileScope(in ProfilerMarker marker) => _scope = marker.Auto();

        public void Dispose() => _scope.Dispose();
#else
        public void Dispose()
        {
        }
#endif
    }
}
