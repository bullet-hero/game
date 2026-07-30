using System.Collections.Generic;
using BH.Core.Models.Interfaces;
using BH.Core.Models.States;
using BH.SDK.Models.Primitives;
using BH.Shared;
using BH.Shared.Primitives;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Serialization;

namespace BH.Core.Models.Scriptables
{
    [CreateAssetMenu(menuName = "Game/Presets/" + nameof(CompositeColliderShapeScriptable),
        fileName = nameof(CompositeColliderShapeScriptable))]
    public class CompositeColliderShapeScriptable : ScriptableObject, ICompositeColliderShape
    {
        [SerializeField] private SerializableGuid _guid = new();
        public ColliderId ColliderId => new(_guid);

        [field: FormerlySerializedAs("Pivot")]
        [field: SerializeField] public float2 VisualPivot { get; private set; } = defaults.pivot;

        [SerializeField] private List<TriangleColliderState> _triangles = new();
        public IReadOnlyList<TriangleColliderState> Triangles => _triangles;
    }
}