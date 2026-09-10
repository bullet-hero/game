using UnityEngine;

namespace BH.Services.Editor.Build
{
    // EDITOR-ONLY, and it holds DATA ONLY - the same split `ShapeGeneratorSettingsScriptable` takes,
    // for the same reason: the work lives in a static class that can be called from a test, and the
    // asset is what an author looks at and changes.
    //
    // WHICH PAIRS EXIST IS NOT A FIELD HERE, and that is the one decision worth defending. The
    // twelve `BuildSpec` assets already answer it - BUILD_CLIENT.md names the pairs, one spec per
    // pair, and `BuildSpecSceneProcessor` fails a build when a pair has none. A list on this asset
    // would be a second answer, and the failure it invites is silent: a pair with a spec and no
    // profile builds with no BH_BUILD_* symbols at all. So the generator scans the specs, and a new
    // pair is created by adding a spec, exactly as it always was.
    //
    // NEITHER IS THE OUTPUT FOLDER. `BuildProfile.CreateBuildProfile` writes to
    // `Assets/Settings/Build Profiles/` and takes no path, so offering a field would be offering a
    // choice that does not exist. The profiles must stay there anyway - Unity keys each profile's
    // remembered build output path on its ASSET PATH, so moving one silently forgets where it
    // builds to, and its own "Create Build Profile" button would keep writing into that folder
    // regardless, splitting the set across two places.
    //
    // What IS a field is what an author could legitimately want to change: which symbols every
    // build carries regardless of pair, and what the two Release-only symbols are called.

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