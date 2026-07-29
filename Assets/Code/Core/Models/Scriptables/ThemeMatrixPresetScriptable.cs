using System;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;
using BH.Shared;
using BH.Shared.Primitives;
using Unity.Mathematics;
using UnityEngine;

namespace BH.Core.Models.Scriptables
{
    [CreateAssetMenu(menuName = "Game/Presets/" + nameof(ThemeMatrixPresetScriptable),
        fileName = nameof(ThemeMatrixPresetScriptable))]
    public class ThemeMatrixPresetScriptable : ScriptableObject
    {
        [SerializeField] private SerializableGuid _guid = SerializableGuid.GetNewGuid();
        [field: SerializeField] public float4[] Matrix { get; private set; }

        public ThemeId ThemeId => new(_guid);

        // [Button]
        private void ResetColors()
        {
            Matrix = new float4[ValueRules.ThemeCount];
            Array.Fill(Matrix, color.white);
#if UNITY_EDITOR
            UnityEditor.EditorUtility.SetDirty(this);
#endif
        }
    }
}