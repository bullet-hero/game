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

        // THERE IS NO SETTER, and that is the point rather than an omission. These assets used to be
        // emitted by a generator that cleared the folder and renumbered from 1 in list order, so
        // deleting one clip shifted the id of every clip after it - and a positive AudioResourceId is
        // written into level files and covered by a licence range, so a shift changes what an old
        // level plays and who it credits. The presets are authored by hand now, one id assigned once,
        // and Core.Tests' GamePresetCatalog is the frozen record every one of them is checked against.
    }
}