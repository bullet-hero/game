using BH.SDK.Models.Primitives.Resources;
using UnityEngine;

namespace BH.Core.Models.Scriptables
{
    [CreateAssetMenu(menuName = "Game/Presets/" + nameof(AudioResourceScriptable),
        fileName = nameof(AudioResourceScriptable))]
    public class AudioResourceScriptable : ScriptableObject
    {
        [SerializeField] private AudioResourceId _audioResourceId;
        public AudioResourceId AudioResourceId => _audioResourceId;
        [SerializeField] private AudioClip _clip;
        public AudioClip Clip => _clip;
        [SerializeField] private AudioResourceGroupScriptable _group;
        public AudioResourceGroupScriptable Group => _group;

#if UNITY_EDITOR
        public void EditorSetData(AudioResourceId audioResourceId, AudioClip clip, AudioResourceGroupScriptable group)
        {
            _audioResourceId = audioResourceId;
            _clip = clip;
            _group = group;
        }
#endif
    }
}