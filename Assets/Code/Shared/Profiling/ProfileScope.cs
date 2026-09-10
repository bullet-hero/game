using System;
#if UNITY_EDITOR || BH_PROFILING
using Unity.Profiling;
#endif

namespace BH.Shared.Profiling
{
    // THE GATE IS `UNITY_EDITOR || BH_PROFILING`, AND `BH_PROFILING` IS NEVER IN PLAYER SETTINGS.
    // The Debug build profiles define it (BuildProfileGenerator.Defines) and nothing else does, so a
    // release build satisfies neither half and every member below compiles to an empty struct. Doing
    // it this way rather than with a project-wide symbol closes a real hole: the comment on
    // BuildProfileGeneratorScriptable._sharedDefines records that it is unknown "whether or not Unity
    // appends profile defines to the project-wide ones", so a symbol left in Player Settings might or
    // might not reach a release binary. There is no project-wide symbol here to leak.
    //
    // WHY A STRUCT AND NOT `[Conditional]`. An attribute cannot remove a call that RETURNS something,
    // and a scope has to return the thing that closes it - so the `using` form always emits a call.
    // What it emits in release is a constructor with no body and a `Dispose` with no body on a
    // `readonly struct`, which both Mono and IL2CPP inline away. That trade buys the one property
    // `[Conditional]` pairs cannot offer: an early `return` or a thrown exception cannot leave a
    // marker open, and `LevelPlayer.Simulate` is full of early returns. Linear code uses the
    // `[Conditional]` pairs in `Profile` instead, where the guarantee is the compiler's rather than
    // the inliner's.

    /// <summary>
    /// A profiler sample that closes itself. Obtained from <see cref="Profile"/> and used as
    /// <c>using var _ = Profile.Simulate();</c>; compiles to nothing outside the Editor and
    /// development builds.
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
