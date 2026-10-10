using System;
using System.Collections.Generic;
using BH.Core.Models.Scriptables;
using LightSide;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.VFX;

namespace BH.Core
{
    [CreateAssetMenu(menuName = "Game/Core/" + nameof(GameResources),
        fileName = nameof(GameResources))]
    public class GameResources : ScriptableObject
    {
        [SerializeField] private Color _loadingColor = new Color32(26, 26, 26, 255);
        public Color LoadingColor => _loadingColor;
        
        [SerializeField] private Color _defaultColor = new Color32(0, 0, 0, 255);
        public Color DefaultColor => _defaultColor;
        
        [Header("Resources")]
        
        [SerializeField] private Mesh _shapeMesh;
        public Mesh ShapeMesh => _shapeMesh;
        
        [SerializeField] private Material _shapeMaterialTransparent;
        public Material ShapeMaterialTransparent => _shapeMaterialTransparent;
        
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
        
        // No texture preset tier: a shape is real geometry (_compositeShapes -> _shapeMeshes), so the only
        // textures a level sees are its own plus TextureResourceId.Null. The atlas asset is referenced by
        // nothing here.

        [Header("Default Presets")]
        
        [SerializeField] private FontResourceScriptable[] _fontPresets = Array.Empty<FontResourceScriptable>();
        public IReadOnlyList<FontResourceScriptable> FontPresets => _fontPresets;
        
        [SerializeField] private AudioResourceScriptable[] _audioPresets = Array.Empty<AudioResourceScriptable>();
        public IReadOnlyList<AudioResourceScriptable> AudioPresets => _audioPresets;
        
        // One asset carries geometry and mesh per entry (no second array to keep index-aligned). Generated
        // output, never authored by hand: ShapePresetLibraryScriptable.
        [SerializeField] private ShapePresetLibraryScriptable _shapePresets;
        public ShapePresetLibraryScriptable ShapePresets => _shapePresets;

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