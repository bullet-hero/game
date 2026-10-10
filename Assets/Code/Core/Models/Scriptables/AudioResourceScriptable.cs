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

        // There is no setter on purpose: a positive AudioResourceId is written into level files and covered
        // by a licence range, so a shifted id changes what an old level plays. Ids are assigned once, by
        // hand; the frozen record is Core.Tests' GamePresetCatalog.
    }
}