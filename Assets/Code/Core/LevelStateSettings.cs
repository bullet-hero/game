using System;
using System.Collections.Generic;
using LightSide;
using UnityEngine;
using UnityEngine.Audio;

namespace Core
{
    [CreateAssetMenu(menuName = "Game/" + nameof(LevelStateSettings),
        fileName = nameof(LevelStateSettings))]
    public class LevelStateSettings : ScriptableObject
    {
        [field: Header("Resources")]
        [field: SerializeField] public Material TextureMaterial { get; private set; }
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
        
        public int GameDefinedTexturesCount => _texturePresets.Length;
        public int GameDefinedFontsCount => _fontPresets.Length;
        public int GameDefinedAudiosCount => _audioMixerGroups.Length;

        [field: Header("Values")]
        [field: SerializeField] public int DefaultUserResourcesCapacity { get; private set; } = 32;
    }
}