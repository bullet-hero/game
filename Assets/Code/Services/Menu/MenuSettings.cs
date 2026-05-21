using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.Menu
{
    [CreateAssetMenu(menuName = "Game/Menu/" + nameof(MenuSettings),
        fileName = nameof(MenuSettings))]
    public class MenuSettings : ScriptableObject
    {
        [field: SerializeField] public VisualTreeAsset LevelPreviewTemplate { get; private set; }
    }
}