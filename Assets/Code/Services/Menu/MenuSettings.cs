using BH.Services.Menu.Services;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.Menu
{
    [CreateAssetMenu(menuName = "Game/ServicesMenu/" + nameof(MenuSettings),
        fileName = nameof(MenuSettings))]
    public class MenuSettings : ScriptableObject
    {
        [SerializeField] private VisualTreeAsset _levelPreviewTemplate;
        public VisualTreeAsset LevelPreviewTemplate => _levelPreviewTemplate;
    }
}