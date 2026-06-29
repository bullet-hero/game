using System;
using BH.Core.Models.Groups;
using BH.Core.Services.Registries;

namespace BH.Core
{
    public struct LevelState : IDisposable
    {
        public SettingsGroup Settings;
        
        // Data
        public IdsGroup Ids;
        public ThemesGroup Themes;
        public CameraGroup Camera;
        public PlayerGroup Player;
        
        // Game
        public RectInstancesGroup RectInstances;
        public TextureInstancesGroup TextureInstances;
        public EffectInstancesGroup EffectInstances;
        public TextInstancesGroup TextInstances;
        
        // Other
        public AudioGroup Audio;
        public ColliderGroup Colliders;

        public bool Initialized { get; internal set; }

        public LevelState(ResourceSettings settings, GameResources resources, TextureRegistry textureRegistry)
        {
            Settings = SettingsGroup.CreateDefault();
            Ids = new IdsGroup(settings.RectInstancesCapacity, settings.InframeCapacity, settings.AudioCapacity);
            Themes = new ThemesGroup(settings.ThemesCapacity, settings.ThemeKeysCapacity);
            Camera = new CameraGroup(settings.CameraKeysCapacity);
            Player = new PlayerGroup(settings.PlayerKeysCapacity);
            
            RectInstances = new RectInstancesGroup(settings.RectInstancesCapacity, settings.InstanceKeysCapacity);
            TextureInstances = new TextureInstancesGroup(settings.TextureInstancesCapacity,
                settings.InstanceKeysCapacity, resources.TexturePresetsCount);
            TextureInstances.AddTextures(resources, textureRegistry);
            EffectInstances = new EffectInstancesGroup(settings.EffectInstancesCapacity);
            TextInstances = new TextInstancesGroup(settings.TextInstancesCapacity, settings.InstanceKeysCapacity);
            
            Audio = new AudioGroup(settings.AudioCapacity, settings.InstanceKeysCapacity);
            Colliders = new ColliderGroup(settings.CompositeShapeCapacity, settings.ShapeKeysCapacity);
            Initialized = true;
        }

        public void Dispose()
        {
            Initialized = false;
            Ids.Dispose();
            Themes.Dispose();
            Camera.Dispose();
            Player.Dispose();
            
            RectInstances.Dispose();
            TextureInstances.Dispose();
            EffectInstances.Dispose();
            TextInstances.Dispose();
            
            Audio.Dispose();
            Colliders.Dispose();
        }
    }
}