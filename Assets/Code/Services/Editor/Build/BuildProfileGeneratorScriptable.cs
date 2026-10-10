using UnityEngine;

namespace BH.Services.Editor.Build
{
    // Editor-only, data only (the work lives in a static class a test can call). Which pairs exist is NOT a
    // field: the BuildSpec assets answer it, and a second list would be a silent second answer. Nor is the
    // output folder, which Unity fixes and keys the remembered build path on (BUILD_SPECIFICATIONS.md).

    /// <summary> What the build profile generator writes into every profile. </summary>
    [CreateAssetMenu(menuName = "Game/Build/" + nameof(BuildProfileGeneratorScriptable),
        fileName = nameof(BuildProfileGeneratorScriptable))]
    public class BuildProfileGeneratorScriptable : ScriptableObject
    {
        [Tooltip("Symbols every profile carries, whatever its pair or variant. These are also in " +
                 "Player Settings; a profile repeats them so it is correct whether or not Unity " +
                 "appends profile defines to the project-wide ones.")]
        [SerializeField]
        private string[] _sharedDefines = { "UNITEXT", "BHSDK_UNITY" };

        [Tooltip("Defined by Release profiles and by nothing else. Every [BurstCompile] in the " +
                 "project sits behind it.")]
        [SerializeField]
        private string _burstDefine = "BH_USE_BURST";

        [Tooltip("Defined by Release profiles and by nothing else. Every Il2CppSetOption in " +
                 "the project sits behind it, so a Debug build keeps il2cpp's null and array " +
                 "bounds checks and reports a bad index as an exception rather than as a " +
                 "wild write.")]
        [SerializeField]
        private string _noChecksDefine = "BH_NO_CHECKS";

        [Tooltip("Defined by DEBUG profiles and by nothing else - the mirror image of the two above. " +
                 "Every profiler marker in the project sits behind it, so a release build carries " +
                 "no instrumentation at all. Deliberately absent from Player Settings: the code " +
                 "asks for 'UNITY_EDITOR || BH_PROFILING', so the Editor is covered without a " +
                 "project-wide symbol that might leak into a release binary.")]
        [SerializeField]
        private string _profilingDefine = "BH_PROFILING";

        /// <summary> Symbols written into every profile regardless of pair or variant. </summary>
        public string[] SharedDefines => _sharedDefines;

        /// <summary> The symbol that turns Burst on, written by Release profiles only. </summary>
        public string BurstDefine => _burstDefine;

        /// <summary> The symbol that drops il2cpp's null and array bounds checks on the types
        /// that opted in, written by Release profiles only. </summary>
        public string NoChecksDefine => _noChecksDefine;

        /// <summary> The symbol that turns this project's profiler markers on, written by Debug
        /// profiles only. </summary>
        public string ProfilingDefine => _profilingDefine;
    }
}