using UnityEngine;

namespace BH.Core.Models.Scriptables
{
    [CreateAssetMenu(menuName = "Game/Presets/" + nameof(AudioResourceGroupScriptable),
        fileName = nameof(AudioResourceGroupScriptable))]
    public class AudioResourceGroupScriptable : ScriptableObject
    {
        [SerializeField] private string _groupName;
        public string GroupName => _groupName; // TODO make localization
        // TODO add proper credits
    }
}