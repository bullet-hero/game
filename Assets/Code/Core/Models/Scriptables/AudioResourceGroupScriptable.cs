using UnityEngine;

namespace BH.Core.Models.Scriptables
{
    [CreateAssetMenu(menuName = "Game/Presets/" + nameof(AudioResourceGroupScriptable),
        fileName = nameof(AudioResourceGroupScriptable))]
    public class AudioResourceGroupScriptable : ScriptableObject
    {
        [field: SerializeField] public string GroupName { get; private set; } // TODO make localization
        // TODO add proper credits
    }
}