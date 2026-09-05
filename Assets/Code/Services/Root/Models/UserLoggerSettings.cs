using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.Root.Models
{
    [CreateAssetMenu(menuName = "Game/ServicesRoot/" + nameof(UserLoggerSettings),
        fileName = nameof(UserLoggerSettings))]
    public class UserLoggerSettings : ScriptableObject
    {
        [SerializeField] private int _capacity = 1024;
        public int Capacity => _capacity;

        // How many of the retained entries (out of Capacity) ErrorReportService embeds into a
        // crash report - a cap, not a second buffer, so it can never exceed what's actually
        // still in memory (a session with fewer than Capacity log lines yet just reports all of them).
        [SerializeField] private int _maxReportEntries = 200;
        public int MaxReportEntries => _maxReportEntries;

        [SerializeField] private Color[] _colors = new Color[6] {
            Color.dodgerBlue,
            Color.aliceBlue,
            Color.yellowNice,
            Color.orangeRed,
            Color.red,
            Color.darkRed,
        };

        [SerializeField] private VectorImage[] _textures = new VectorImage[6];
        
        public Color[] Colors => _colors;
        public VectorImage[] Textures => _textures;
    }
}