using System;
using System.Collections.Generic;
using BH.Core.Models.Scriptables;
using BH.SDK.Models.Primitives.Resources;
using BH.SDK.Utils;
using LightSide;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Assertions;
using UnityEngine.Audio;
using UnityEngine.U2D;
using UnityEngine.VFX;

namespace BH.Core
{
    [CreateAssetMenu(menuName = "Game/Core/" + nameof(GameResources),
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
        [field: SerializeField] public int TexturePresetsCount { get; private set; }
        [field: SerializeField] public Texture2D TexturePresetsAtlas { get; private set; }
        [field: SerializeField] public int SplitCount { get; private set; } = 16;
        
        public float4 CalculateAtlasUV(int textureResourceIndex)
        {
            var maxCount = SplitCount * SplitCount;
            Assert.IsTrue(textureResourceIndex < maxCount,
                $"Index texture out of bounds, {textureResourceIndex} < {maxCount}");
            
            var unit = 1f / SplitCount;
            DimensionalIndexer2.GetIndexes(textureResourceIndex,
                SplitCount, out var indexWidth, out var indexHeight);
            
            var xOffset = unit * indexWidth;
            var yOffset = 1f - unit * (indexHeight + 1);
            // Debug.Log($"index={textureResourceId}, unit={unit}, xOffset={xOffset}, yOffset={yOffset}");
            return new float4(unit, unit, xOffset, yOffset);
        }
        public static TextureResourceId GetTextureResourceId(int textureResourceIndex)
            => new(TextureResourceId.MinGameDefinedValue + textureResourceIndex);
        
        [SerializeField] private FontResourceScriptable[] _fontPresets = Array.Empty<FontResourceScriptable>();
        public IReadOnlyList<FontResourceScriptable> FontPresets => _fontPresets;
        
        [SerializeField] private AudioResourceScriptable[] _audioPresets = Array.Empty<AudioResourceScriptable>();
        public IReadOnlyList<AudioResourceScriptable> AudioPresets => _audioPresets;
        
        [SerializeField] private CompositeColliderShapeScriptable[] _compositeShapes = Array.Empty<CompositeColliderShapeScriptable>();
        public IReadOnlyList<CompositeColliderShapeScriptable> CompositeShapes => _compositeShapes;

        [SerializeField] private EasePresetScriptable[] _easePresets = Array.Empty<EasePresetScriptable>();
        public IReadOnlyList<EasePresetScriptable> EasePresets => _easePresets;
        
        [SerializeField] private ThemeMatrixPresetScriptable[] _themeMatrixPresets = Array.Empty<ThemeMatrixPresetScriptable>();
        public IReadOnlyList<ThemeMatrixPresetScriptable> ThemeMatrixPresets => _themeMatrixPresets;
        
        [SerializeField] private EffectDataPresetScriptable[] _effectDataPresets = Array.Empty<EffectDataPresetScriptable>();
        public IReadOnlyList<EffectDataPresetScriptable> EffectDataPresets => _effectDataPresets;

        // One list per resource family, because which family an asset applies to is decided by the
        // list it sits in rather than by a field on the asset - see GameResourceMetaScriptable.
        // Order here is the order attribution is shown in: Textures, Audios, Fonts.

        [Header("Licensing")]
        [SerializeField] private GameResourceMetaScriptable[] _textureMetas = Array.Empty<GameResourceMetaScriptable>();
        public IReadOnlyList<GameResourceMetaScriptable> TextureMetas => _textureMetas;

        [SerializeField] private GameResourceMetaScriptable[] _audioMetas = Array.Empty<GameResourceMetaScriptable>();
        public IReadOnlyList<GameResourceMetaScriptable> AudioMetas => _audioMetas;

        [SerializeField] private GameResourceMetaScriptable[] _fontMetas = Array.Empty<GameResourceMetaScriptable>();
        public IReadOnlyList<GameResourceMetaScriptable> FontMetas => _fontMetas;
    }
}