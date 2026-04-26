using System.Collections.Generic;
using Core.Models.Interfaces;
using Core.Models.Values;
using UnityEngine;

namespace Core.Models.Scriptables
{
    [CreateAssetMenu(menuName = "Game/Presets/" + nameof(CompositeColliderShapeScriptable),
        fileName = nameof(CompositeColliderShapeScriptable))]
    public class CompositeColliderShapeScriptable : ScriptableObject, ICompositeColliderShape
    {
        [field: SerializeField] public int ColliderId { get; private set; }

        [SerializeField] private List<ColliderShapeState> _colliders = new();
        public IReadOnlyList<ColliderShapeState> Colliders => _colliders;
    }
}