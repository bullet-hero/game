using UnityEngine;

namespace BH.Services.Editor.Launch
{
    // WHY AN ASSET AND NOT THE EDITOR'S OWN COMMAND LINE: `Environment.GetCommandLineArgs()` in the
    // Editor describes UNITY - the project path, whatever the IDE or the Hub appended - and none of
    // it was typed with this game in mind. It also could not be changed without restarting the
    // Editor, which is exactly the loop this exists to remove: an author edits one line, presses
    // Play, and the game boots as though it had been launched that way.
    //
    // It is an ASSET rather than an EditorPref because a launch line is content an author reads,
    // compares and keeps several of - a spare one for the editor, one for a level they are testing -
    // and a pref is invisible, per-machine and impossible to look at. Being an asset also means the
    // toggle is right beside the line it disables.
    //
    // NONE OF IT REACHES A BUILD: this type lives in `Services.Editor`, an Editor-only assembly, and
    // a player reads the process's real command line and nothing else.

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