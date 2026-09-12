using System;
using BH.SDK;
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
        [SerializeField] private SerializableGuid _guid = new();
        [SerializeField] private float4[] _matrix;
        public float4[] Matrix => _matrix;

        public ThemeId ThemeId => new(_guid);

        // [Button]
        private void ResetColors()
        {
            _matrix = new float4[ValueRules.ThemeCount];
            Array.Fill(_matrix, color.white);
#if UNITY_EDITOR
            UnityEditor.EditorUtility.SetDirty(this);
#endif
        }
    }
}