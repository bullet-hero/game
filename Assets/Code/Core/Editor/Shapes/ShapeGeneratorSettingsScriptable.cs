#if UNITY_EDITOR
using BH.Core.Models.Scriptables;
using UnityEngine;

namespace BH.Core.Editor.Shapes
{
    // EDITOR-ONLY ON PURPOSE, and it lives in Core.Editor rather than beside the library it writes.
    // Nothing at runtime may reach a generator's settings: the built-in shapes are output, and a
    // runtime reference to the thing that produces them is a runtime reference to a code emitter.
    //
    // The output path is a SETTING rather than a constant because the file it writes lands inside a
    // git submodule (Assets/Plugins/BulletHeroSDK, its own repository - see the project's Rule 4).
    // Writing into somebody else's repo from a hardcoded string is exactly the kind of thing that
    // should be visible in an asset an author can look at, change, or point somewhere else while
    // they review the diff.

    /// <summary> What the built-in shape generator writes, and where. </summary>
    [CreateAssetMenu(menuName = "Game/Presets/" + nameof(ShapeGeneratorSettingsScriptable),
        fileName = nameof(ShapeGeneratorSettingsScriptable))]
    public class ShapeGeneratorSettingsScriptable : ScriptableObject
    {
        [SerializeField] private ShapePresetLibraryScriptable _library;

        [Tooltip("Project-relative path of the generated ShapeId constants file.")]
        [SerializeField] private string _shapeIdOutputPath =
            "Assets/Plugins/BulletHeroSDK/Models/Primitives/ShapeId.g.cs";

        [Tooltip("Write the constants file as well as the shape library.")]
        [SerializeField] private bool _emitShapeIds = true;

        /// <summary> The one asset every built-in shape and its baked mesh land in. </summary>
        public ShapePresetLibraryScriptable Library => _library;

        public string ShapeIdOutputPath => _shapeIdOutputPath;
        public bool EmitShapeIds => _emitShapeIds;
    }
}
#endif
