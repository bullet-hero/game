using UnityEngine;

namespace BH.Core.Models.Scriptables
{
    // WHICH PACK A BUILT-IN SOUND CAME FROM, and nothing else. It is authoring metadata: the preset
    // generator writes it onto every AudioResourceScriptable it emits, and the audio picker shows
    // it under a preset's name so two dozen clicks and rollovers are legible as two packs rather
    // than as one undifferentiated list.
    //
    // LICENSING IS NOT HERE, and looking for it here is the mistake this note exists to stop. What
    // a pack is licensed as, who to credit and where the canonical page is all live on
    // GameResourceMetaScriptable (Assets/Settings/Licensing/), which covers id RANGES rather than
    // groups - see its own header. A group and a license asset happen to line up one-to-one today;
    // that is a fact about the two Kenney packs, not a contract, and neither may derive from the
    // other.
    //
    // THE NAME IS A LOCALIZATION KEY, not the text. It is shown to the author, so it follows the
    // language like every other string on that screen; the ILocalizedText Get contract keeps a miss
    // legible by returning the key itself, so a group whose entry was never written reads as
    // "editor_audio-group_..." rather than as a blank line.

    /// <summary> One pack of built-in audio presets. </summary>
    [CreateAssetMenu(menuName = "Game/Presets/" + nameof(AudioResourceGroupScriptable),
        fileName = nameof(AudioResourceGroupScriptable))]
    public class AudioResourceGroupScriptable : ScriptableObject
    {
        [SerializeField] private string _nameKey;

        /// <summary> Localization key of the pack's display name. </summary>
        public string NameKey => _nameKey;
    }
}