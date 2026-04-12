using System;
using System.Collections.Generic;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.VFX;

namespace BH.Player
{
    [CreateAssetMenu(menuName = "Player/" + nameof(LevelPlayerSettings),
        fileName = nameof(LevelPlayerSettings))]
    public class LevelPlayerSettings : ScriptableObject
    {
        [field: Header("Resources")]
        [field: SerializeField] public Material TextureMaterial { get; private set; }
        [field: SerializeField] public Mesh TextureMesh { get; private set; }
        
        [SerializeField] private Texture[] _texturePresets = Array.Empty<Texture>();
        public IReadOnlyList<Texture> TexturePresets => _texturePresets;
        
        [field: SerializeField] public VisualEffect UniversalVFX { get; private set; }

        [field: Header("Values")]
        [field: SerializeField] public float LayerCoefficient { get; private set; } = 0.1f;
        [field: SerializeField] public float CameraHeight { get; private set; } = 10f;
        
        /// <summary> Max instances in frame </summary>
        [field: Header("Limits")]
        [field: SerializeField] public int MaxFrameInstances { get; private set; } = 10000;
    }
}