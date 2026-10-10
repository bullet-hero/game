using UnityEngine;

namespace BH.Services.Editor.Launch
{
    // An asset rather than the Editor's command line (which describes UNITY) or an EditorPref (invisible,
    // per-machine): a launch line is content an author keeps several of. Editor-only; no build sees it.

    /// <summary> The command line Play mode pretends the game was launched with. </summary>
    [CreateAssetMenu(menuName = "Game/Editor/" + nameof(LaunchArgsScriptable),
        fileName = nameof(LaunchArgsScriptable))]
    public class LaunchArgsScriptable : ScriptableObject
    {
        [Tooltip("Apply the line below to Play mode. Off means this session has no launch arguments.")] [SerializeField]
        private bool _enabled;

        [Tooltip("Exactly what would follow the executable's name. Quote a path that has spaces in it.\n" +
                 "--menu | --editor | --game | --settings [tab], --level <LevelId or folder>, --speed, --lives, --seed, --bot, --checkpoints, --autosave on|off, --suppress-game-saves")]
        [SerializeField]
        [TextArea(2, 4)]
        private string _arguments = "--menu";

        /// <summary> Whether the line applies at all. </summary>
        public bool Enabled => _enabled;

        /// <summary> The line, as typed. </summary>
        public string Arguments => _arguments;
    }
}