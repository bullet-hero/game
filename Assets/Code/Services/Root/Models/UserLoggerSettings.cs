using UnityEngine;

namespace BH.Services.Root.Models
{
    [CreateAssetMenu(menuName = "Game/ServicesRoot/" + nameof(UserLoggerSettings),
        fileName = nameof(UserLoggerSettings))]
    public class UserLoggerSettings : ScriptableObject
    {
        [field: SerializeField] public int Capacity { get; private set; } = 1024;

        // How many of the retained entries (out of Capacity) ErrorReportService embeds into a
        // crash report - a cap, not a second buffer, so it can never exceed what's actually
        // still in memory (a session with fewer than Capacity log lines yet just reports all of them).
        [field: SerializeField] public int MaxReportEntries { get; private set; } = 200;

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