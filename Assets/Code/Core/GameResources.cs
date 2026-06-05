using System;
using System.Collections.Generic;
using BH.Core.Models.Scriptables;
using LightSide;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.VFX;

namespace BH.Core
{
    [CreateAssetMenu(menuName = "Game/Settings/" + nameof(GameResources),
        fileName = nameof(GameResources))]
    public class GameResources : ScriptableObject
    {
        [field: Header("Resources")]
        [field: SerializeField] public Mesh TextureMesh { get; private set; }
        [field: SerializeField] public Material TextureMaterial { get; private set; }
        [field: SerializeField] public VisualEffect UniversalVFX { get; private set; }
        [field: SerializeField] public VisualEffectAsset[] Effects { get; private set; }
        [field: SerializeField] public AudioSource TrackPrefab { get; private set; }
        [field: SerializeField] public UniTextWorld TextPrefab { get; private set; }
        [field: SerializeField] public UniTextWorld TextCachePrefab { get; private set; }
        
        [SerializeField] private AudioMixer[] _audioMixers = Array.Empty<AudioMixer>();
        public IReadOnlyList<AudioMixer> AudioMixers => _audioMixers;
        
        [SerializeField] private AudioMixerGroup[] _audioMixerGroups = Array.Empty<AudioMixerGroup>();
        public IReadOnlyList<AudioMixerGroup> AudioMixerGroups => _audioMixerGroups;
        
        [field: Header("Default Presets")]
        
        [SerializeField] private Texture2D[] _texturePresets = Array.Empty<Texture2D>();
        public IReadOnlyList<Texture2D> TexturePresets => _texturePresets;
        
        [SerializeField] private UniTextFont[] _fontPresets = Array.Empty<UniTextFont>();
        public IReadOnlyList<UniTextFont> FontPresets => _fontPresets;
        
        [SerializeField] private AudioClip[] _audioPresets = Array.Empty<AudioClip>();
        public IReadOnlyList<AudioClip> AudioPresets => _audioPresets;
        
        [SerializeField] private CompositeColliderShapeScriptable[] _compositeShapes = Array.Empty<CompositeColliderShapeScriptable>();
        public IReadOnlyList<CompositeColliderShapeScriptable> CompositeShapes => _compositeShapes;
    }
}