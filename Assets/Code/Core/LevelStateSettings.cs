using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

namespace Core
{
    [CreateAssetMenu(menuName = "Game/" + nameof(LevelStateSettings),
        fileName = nameof(LevelStateSettings))]
    public class LevelStateSettings : ScriptableObject
    {
        [field: SerializeField] public Material TextureMaterial { get; private set; }
        
        [SerializeField] private Texture2D[] _texturePresets = Array.Empty<Texture2D>();
        public IReadOnlyList<Texture2D> TexturePresets => _texturePresets;
        
        [SerializeField] private AudioMixer[] _audioMixers = Array.Empty<AudioMixer>();
        public IReadOnlyList<AudioMixer> AudioMixers => _audioMixers;
        
        [SerializeField] private AudioMixerGroup[] _audioMixerGroups = Array.Empty<AudioMixerGroup>();
        public IReadOnlyList<AudioMixerGroup> AudioMixerGroups => _audioMixerGroups;
    }
}