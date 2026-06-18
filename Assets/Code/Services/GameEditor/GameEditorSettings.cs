using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor
{
    [CreateAssetMenu(menuName = "Game/ServicesEditor/" + nameof(GameEditorSettings),
        fileName = nameof(GameEditorSettings))]
    public class GameEditorSettings : ScriptableObject
    {
        [field: SerializeField] public VisualTreeAsset LevelPreviewTemplate { get; private set; }
    }
}