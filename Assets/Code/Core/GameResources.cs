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
using UnityEngine.VFX;

namespace BH.Core
{
    [CreateAssetMenu(menuName = "Game/Core/" + nameof(GameResources),
        fileName = nameof(GameResources))]
    public class GameResources : ScriptableObject
    {
        // Every serialized member here is a plain [SerializeField] field with a read-only property
        // over it, never a [field: SerializeField] auto-property. The auto-property form serializes
        // under the compiler's "<Name>k__BackingField" key, so renaming the property silently renamed
        // the key and dropped the stored reference - no compile error, just every shape rendering as
        // a pink error quad. Renaming a field still means editing the .asset, but the key is now the
        // field name, which is greppable and says what it is.

        [Header("Resources")]
        [SerializeField] private Mesh _shapeMesh;
        public Mesh ShapeMesh => _shapeMesh;
        [SerializeField] private Material _shapeMaterialTransparent;
        public Material ShapeMaterialTransparent => _shapeMaterialTransparent;

        // Null until the opaque material asset exists. RegistryManager falls back to the
        // transparent template and warns rather than failing, so the project keeps running with
        // today's behaviour while the second material is still being authored.
        [SerializeField] private Material _shapeMaterialOpaque;
        public Material ShapeMaterialOpaque => _shapeMaterialOpaque;
        [SerializeField] private VisualEffect _universalVFX;
        public VisualEffect UniversalVFX => _universalVFX;
        [SerializeField] private VisualEffectAsset[] _effects;
        public VisualEffectAsset[] Effects => _effects;
        [SerializeField] private AudioSource _trackPrefab;
        public AudioSource TrackPrefab => _trackPrefab;
        [SerializeField] private UniTextWorld _textPrefab;
        public UniTextWorld TextPrefab => _textPrefab;
        [SerializeField] private UniTextWorld _textCachePrefab;
        public UniTextWorld TextCachePrefab => _textCachePrefab;
        
        [SerializeField] private AudioMixer[] _audioMixers = Array.Empty<AudioMixer>();
        public IReadOnlyList<AudioMixer> AudioMixers => _audioMixers;
        
        [SerializeField] private AudioMixerGroup[] _audioMixerGroups = Array.Empty<AudioMixerGroup>();
        public IReadOnlyList<AudioMixerGroup> AudioMixerGroups => _audioMixerGroups;
        
        [Header("Default Presets")]
        [SerializeField] private int _texturePresetsCount;
        public int TexturePresetsCount => _texturePresetsCount;
        [SerializeField] private Texture2D _texturePresetsAtlas;
        public Texture2D TexturePresetsAtlas => _texturePresetsAtlas;
        [SerializeField] private int _splitCount = 16;
        public int SplitCount => _splitCount;
        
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
        
        [SerializeField] private CompositeShapeScriptable[] _compositeShapes = Array.Empty<CompositeShapeScriptable>();
        public IReadOnlyList<CompositeShapeScriptable> CompositeShapes => _compositeShapes;

        // Baked from _compositeShapes above by Services.UnityEditor's ShapeMeshBaker, and aligned
        // with the atlas cell index rather than with that array - the two are the same 1:1 chain
        // (cell i -> TextureResourceId i+1 -> preset "{i+1}_Name"), but the library is indexed the
        // way the render path asks for it. Null until the first bake; the render path falls back to
        // the quad mesh for any index it cannot resolve.
        [SerializeField] private ShapeMeshLibraryScriptable _shapeMeshes;
        public ShapeMeshLibraryScriptable ShapeMeshes => _shapeMeshes;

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