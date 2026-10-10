using UnityEngine;

namespace BH.Core.Models.Scriptables
{
    // Which pack a built-in sound came from: authoring metadata for the picker, NOTHING else. Licensing is on
    // GameResourceMetaScriptable (id RANGES): a group and a license asset line up today, which is not a
    // contract. The name is a localization key; a miss reads as the key itself.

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