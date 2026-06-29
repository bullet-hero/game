using UnityEngine;

namespace BH.Services.Root.Models
{
    [CreateAssetMenu(menuName = "Game/ServicesRoot/" + nameof(UserLoggerSettings),
        fileName = nameof(UserLoggerSettings))]
    public class UserLoggerSettings : ScriptableObject
    {
        [field: SerializeField] public int Capacity { get; private set; } = 1024;

        [SerializeField] private Color[] _colors = new Color[6] {
            Color.dodgerBlue,
            Color.aliceBlue,
            Color.yellowNice,
            Color.orangeRed,
            Color.red,
            Color.darkRed,
        };

        [SerializeField] private Texture2D[] _textures = new Texture2D[6];
        
        public Color[] Colors => _colors;
        public Texture2D[] Textures => _textures;
    }
}