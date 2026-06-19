using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor
{
    [CreateAssetMenu(menuName = "Game/ServicesEditor/" + nameof(EditorSettings),
        fileName = nameof(EditorSettings))]
    public class EditorSettings : ScriptableObject
    {
        [field: SerializeField] public VisualTreeAsset LevelPreviewTemplate { get; private set; }
        [field: SerializeField] public float LeftWidthPercent { get; private set; } = 25f;
        [field: SerializeField] public float RightWidthPercent { get; private set; } = 25f;
        [field: SerializeField] public float BottomHeightPercent { get; private set; } = 50f;
    }
}