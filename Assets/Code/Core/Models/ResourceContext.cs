using BH.SDK.Models.SettingGroups.Graphics;

namespace BH.Core.Models
{
    // Everything a loader needs that is not the URI itself, which used to be one directory name and
    // is now a RESOLVED BASE - a path on desktop, a jar: URI inside an Android APK - plus how an
    // image is to be TREATED. The two halves of that answer arrive from opposite
    // directions and meet here: TextureSettings is the player's, held as a LIVE REFERENCE into
    // UserSettings so a settings change is picked up by the next load with nothing to push, while
    // Texture is the author's and belongs to one resource, so it is spliced in per resource
    // (WithTexture) rather than carried by the level-wide context.
    //
    // Audio joins them as a third optional: AudioLoadMode decides whether a clip is decoded whole
    // or kept compressed, which is the same kind of answer TextureLoadPlanner gives for an image and
    // is resolved by AudioLoadPlanner for the same reasons.
    //
    // All three are optional by construction: a context built without them loads exactly the way
    // everything did before, since a null TextureSettings resolves to Auto, Auto is what the planner
    // would have chosen anyway, and AudioLoadMode's zero member is the uncompressed one.

    /// <summary>
    /// The per-load context a <see cref="Services.Loaders.IResourceLoader"/> is handed alongside a
    /// URI - which level's folder to resolve it against, and how images are to be loaded here.
    /// </summary>
    public readonly struct ResourceContext
    {
        // A NAME would be enough only while every level lived in one known folder. It does not: a
        // level shipped inside the build resolves against StreamingAssets and a workshop level
        // against somebody else's directory, so the base travels with the context rather than being
        // rebuilt from persistentDataPath by whoever reads it. Renamed rather than repurposed on
        // purpose - every place that read the old field is a compile error this way.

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