using Core;
using UnityEngine;

namespace BH.Player
{
    [CreateAssetMenu(menuName = "Game/" + nameof(LevelFrameStateSettings),
        fileName = nameof(LevelFrameStateSettings))]
    public class LevelFrameStateSettings : ScriptableObject
    {
        [field: SerializeField] public LevelStateSettings StateSettings { get; private set; }
        
        [field: Header("Values")]
        [field: SerializeField] public float LayerCoefficient { get; private set; } = 0.1f;
        [field: SerializeField] public float CameraHeight { get; private set; } = 10f;
        
        /// <summary> Max instances in frame </summary>
        [field: Header("Limits")]
        [field: SerializeField] public int MaxFrameInstances { get; private set; } = 10000;
        [field: SerializeField] public int MaxFrameTracks { get; private set; } = 16;
        [field: SerializeField] public int MaxUserDefinedTextures { get; private set; } = 64;
        [field: SerializeField] public int MaxUserDefinedFonts { get; private set; } = 64;
        [field: SerializeField] public int MaxUserDefinedAudios { get; private set; } = 64;
        
        public int MaxTextureResources => StateSettings.GameDefinedTexturesCount + MaxUserDefinedTextures;
        public int MaxFontResources => StateSettings.GameDefinedFontsCount + MaxUserDefinedFonts;
        public int MaxAudioResources => StateSettings.GameDefinedAudiosCount + MaxUserDefinedAudios;
    }
}