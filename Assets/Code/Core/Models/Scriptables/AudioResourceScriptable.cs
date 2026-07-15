using BH.SDK.Models.Primitives.Resources;
using LightSide;
using UnityEngine;

namespace BH.Core.Models.Scriptables
{
    [CreateAssetMenu(menuName = "Game/Presets/" + nameof(AudioResourceScriptable),
        fileName = nameof(AudioResourceScriptable))]
    public class AudioResourceScriptable : ScriptableObject
    {
        [field: SerializeField] public AudioResourceId AudioResourceId { get; private set; }
        [field: SerializeField] public AudioClip Clip { get; private set; }
    }
}