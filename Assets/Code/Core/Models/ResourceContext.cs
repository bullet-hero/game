using BH.SDK.Models.SettingGroups.Graphics;

namespace BH.Core.Models
{
    // Everything a loader needs besides the URI: a RESOLVED BASE (a path, or a jar: URI) and how an image or
    // clip is TREATED. TextureSettings is the player's LIVE reference; Texture is the author's (WithTexture).
    // All optional.

    /// <summary>
    /// The per-load context a <see cref="Services.Loaders.IResourceLoader"/> is handed alongside a
    /// URI - which level's folder to resolve it against, and how images are to be loaded here.
    /// </summary>
    public readonly struct ResourceContext
    {
        // A base, not a name: a shipped level resolves against StreamingAssets and a workshop level against
        // another directory. Renamed rather than repurposed, so every old reader is a compile error.

        /// <summary> Where the level lives: a resolved path or URI a LevelPath uri hangs off. </summary>
        public readonly string LevelBase;

        /// <summary> The player's own texture settings, or null for the defaults. </summary>
        public readonly TexturesGraphicsSettings TextureSettings;

        /// <summary> What the author stated about the image being loaded. </summary>
        public readonly TextureAuthoring Texture;

        /// <summary> How this session holds a clip in memory - see AudioLoadPlanner. </summary>
        public readonly AudioLoadMode Audio;

        public ResourceContext(string levelBase)
        {
            LevelBase = levelBase;
            TextureSettings = null;
            Texture = TextureAuthoring.Unstated;
            Audio = AudioLoadMode.DecompressOnLoad;
        }

        public ResourceContext(string levelBase, TexturesGraphicsSettings textureSettings,
            AudioLoadMode audio = AudioLoadMode.DecompressOnLoad)
        {
            LevelBase = levelBase;
            TextureSettings = textureSettings;
            Texture = TextureAuthoring.Unstated;
            Audio = audio;
        }

        private ResourceContext(string levelBase, TexturesGraphicsSettings textureSettings,
            in TextureAuthoring texture, AudioLoadMode audio)
        {
            LevelBase = levelBase;
            TextureSettings = textureSettings;
            Texture = texture;
            Audio = audio;
        }

        /// <summary> The same context, for loading one image the author described. </summary>
        public ResourceContext WithTexture(in TextureAuthoring texture)
            => new(LevelBase, TextureSettings, texture, Audio);

        public bool IsValid() => !string.IsNullOrWhiteSpace(LevelBase);
        public bool IsNotValid() => string.IsNullOrWhiteSpace(LevelBase);
    }
}