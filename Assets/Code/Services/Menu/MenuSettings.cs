using BH.Services.Menu.Services;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.Menu
{
    [CreateAssetMenu(menuName = "Game/ServicesMenu/" + nameof(MenuSettings),
        fileName = nameof(MenuSettings))]
    public class MenuSettings : ScriptableObject
    {
        [field: SerializeField] public VisualTreeAsset LevelPreviewTemplate { get; private set; }
    }
}