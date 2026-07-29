using BH.Core.Models.States;
using BH.SDK.Models.Primitives;
using BH.Shared.Primitives;
using UnityEngine;

namespace BH.Core.Models.Scriptables
{
    [CreateAssetMenu(menuName = "Game/Presets/" + nameof(EffectDataPresetScriptable),
        fileName = nameof(EffectDataPresetScriptable))]
    public class EffectDataPresetScriptable : ScriptableObject
    {
        [SerializeField] private SerializableGuid _guid = SerializableGuid.GetNewGuid();
        [field: SerializeField] public EffectState State { get; private set; } = EffectState.Default;

        public EffectId EffectId => new(_guid);
    }
}