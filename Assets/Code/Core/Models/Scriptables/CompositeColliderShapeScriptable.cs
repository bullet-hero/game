using System.Collections.Generic;
using BH.Core.Models.Interfaces;
using BH.Core.Models.States;
using BH.SDK.Models.Primitives;
using BH.SDK.Utils;
using BH.Shared;
using BH.Shared.Primitives;
using NaughtyAttributes;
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

#if UNITY_EDITOR
        // Editor-only authoring convenience - matches the game-defined ColliderId.Xxx constants
        // (BH.SDK.Models.Primitives.ColliderId), which are all GuidHelper.FromIntAtEnd(N) for a
        // fixed N (1=Square, 2=Circle, 3=Triangle, ... same numbering as TextureResourceId). Type
        // the matching N here and press the button instead of hand-computing/pasting a Guid.
        [SerializeField] private int _colliderIndex;

        [Button("Set Guid From Index")]
        private void SetGuidFromIndex()
        {
            _guid = GuidHelper.FromIntAtEnd(_colliderIndex);
            UnityEditor.EditorUtility.SetDirty(this);
        }
#endif

        [field: FormerlySerializedAs("Pivot")]
        [field: SerializeField] public float2 VisualPivot { get; private set; } = defaults.pivot;

        [SerializeField] private List<TriangleColliderState> _triangles = new();
        public IReadOnlyList<TriangleColliderState> Triangles => _triangles;
    }
}