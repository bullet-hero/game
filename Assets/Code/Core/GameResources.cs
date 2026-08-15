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
        
        // The texture preset tier is gone: _texturePresetsCount, _texturePresetsAtlas, _splitCount,
        // CalculateAtlasUV and GetTextureResourceId all described the 80 built-in shapes painted into
        // one 2048 atlas, and a shape is real geometry now (_compositeShapes -> _shapeMeshes). The
        // game ships no image of its own any more, so the ONLY textures a level ever sees are its
        // own user-defined ones plus TextureResourceId.Null. The atlas asset itself is untouched on
        // disk - it is simply referenced by nothing here.

        [Header("Default Presets")]
        
        [SerializeField] private FontResourceScriptable[] _fontPresets = Array.Empty<FontResourceScriptable>();
        public IReadOnlyList<FontResourceScriptable> FontPresets => _fontPresets;
        
        [SerializeField] private AudioResourceScriptable[] _audioPresets = Array.Empty<AudioResourceScriptable>();
        public IReadOnlyList<AudioResourceScriptable> AudioPresets => _audioPresets;
        
        [SerializeField] private CompositeShapeScriptable[] _compositeShapes = Array.Empty<CompositeShapeScriptable>();
        public IReadOnlyList<CompositeShapeScriptable> CompositeShapes => _compositeShapes;

        // Baked from _compositeShapes above by Core.Editor's ShapeMeshBaker, index-aligned with that
        // array. It used to be aligned with the atlas cell index instead, which was the same number
        // by construction (cell i -> TextureResourceId i+1 -> preset "{i+1}_Name") - with the atlas
        // gone the array is the only ordering left, and it is the one the bake already walked.
        // Null until the first bake; an index that resolves to no mesh draws nothing.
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