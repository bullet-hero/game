using System;
using System.Collections.Generic;
using Core.Models.Scriptables;
using LightSide;
using UnityEngine;
using UnityEngine.Audio;

namespace Core
{
    [CreateAssetMenu(menuName = "Game/Settings/" + nameof(LevelStateSettings),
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
        
        [SerializeField] private CompositeColliderShapeScriptable[] _compositeShapes = Array.Empty<CompositeColliderShapeScriptable>();
        public IReadOnlyList<CompositeColliderShapeScriptable> CompositeShapes => _compositeShapes;

        [field: Header("Values")]
        [field: SerializeField] public int DefaultUserResourcesCapacity { get; private set; } = 32;
        [field: SerializeField] public int MaxFontTextLength { get; private set; } = 512;
        [field: SerializeField] public int MaxTextAlloc { get; private set; } = 512;
        [field: SerializeField] public int PrefabPoolCapacity { get; private set; } = 1024;
        [field: SerializeField] public int ResourcePoolCapacity { get; private set; } = 16;
        
        [field: SerializeField] public int MaxUserDefinedTextures { get; private set; } = 64;
        [field: SerializeField] public int MaxUserDefinedFonts { get; private set; } = 64;
        [field: SerializeField] public int MaxUserDefinedAudios { get; private set; } = 64;
        
        [field: SerializeField] public int ResourceLoadingLimitCount { get; private set; } = 2;
        [field: SerializeField] public int ResourceDefaultWebTimeout { get; private set; } = 5;
        
        public int GameDefinedTexturesCount => _texturePresets.Length;
        public int GameDefinedFontsCount => _fontPresets.Length;
        public int GameDefinedAudiosCount => _audioMixerGroups.Length;
        
        public int MaxTextureResources => GameDefinedTexturesCount + MaxUserDefinedTextures;
        public int MaxFontResources => GameDefinedFontsCount + MaxUserDefinedFonts;
        public int MaxAudioResources => GameDefinedAudiosCount + MaxUserDefinedAudios;
    }
}