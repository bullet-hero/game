#if UNITY_EDITOR
using BH.Core.Models.Scriptables;
using UnityEngine;

namespace BH.Core.Editor.Shapes
{
    // Editor-only on purpose, and the output path is a setting because it lands in the SDK submodule.
    // Why: Docs/Architecture/SHAPE_GENERATION.md

    /// <summary> What the built-in shape generator writes, and where. </summary>
    [CreateAssetMenu(menuName = "Game/Presets/" + nameof(ShapeGeneratorSettingsScriptable),
        fileName = nameof(ShapeGeneratorSettingsScriptable))]
    public class ShapeGeneratorSettingsScriptable : ScriptableObject
    {
        [SerializeField] private ShapePresetLibraryScriptable _library;

        [Tooltip("Project-relative path of the generated ShapeId constants file.")]
        [SerializeField] private string _shapeIdOutputPath =
            "Assets/Plugins/BH.SDK/Models/Primitives/ShapeId.g.cs";

        [Tooltip("Write the constants file as well as the shape library.")]
        [SerializeField] private bool _emitShapeIds = true;

        /// <summary> The one asset every built-in shape and its baked mesh land in. </summary>
        public ShapePresetLibraryScriptable Library => _library;

        public string ShapeIdOutputPath => _shapeIdOutputPath;
        public bool EmitShapeIds => _emitShapeIds;
    }
}
#endif
