using BH.Core.Utils;
using BH.SDK.Models.Enums;
using NaughtyAttributes;
using UnityEngine;

namespace BH.Core.Models.Scriptables
{
    /// <summary>
    /// One preview curve per EaseType, baked ahead of time (mirrors ShapePresetLibraryScriptable's
    /// "pre-baked shape data, drawn later via Painter2D" pattern - see EasePreviewCanvas/
    /// EaseSelectorView). The author creates one asset per EaseType (GameResources.EasePresets)
    /// and (re)bakes Points via the Regenerate context menu below whenever Easings.Get changes.
    /// </summary>
    [CreateAssetMenu(menuName = "Game/Presets/" + nameof(EasePresetScriptable), fileName = nameof(EasePresetScriptable))]
    public class EasePresetScriptable : ScriptableObject
    {
        public const int DefaultSampleCount = 32;

        [SerializeField] private EaseType _ease;
        public EaseType Ease => _ease;

        [SerializeField] private Vector2[] _points = System.Array.Empty<Vector2>();
        public Vector2[] Points => _points;

#if UNITY_EDITOR
        [Button("Regenerate")]
        private void Regenerate() => Regenerate(DefaultSampleCount);

        public void Regenerate(int sampleCount)
        {
            _points = new Vector2[sampleCount];
            for (var i = 0; i < sampleCount; i++)
            {
                var x = i / (float)(sampleCount - 1);
                var y = Easings.Get(x, Ease);
                _points[i] = new Vector2(x, y);
            }
            UnityEditor.EditorUtility.SetDirty(this);
        }
#endif
    }
}
