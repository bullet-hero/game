using BH.SDK.Models.Enums.Resources;
using BH.SDK.Models.SettingGroups.Graphics;

namespace BH.Core.Models
{
    // Everything a loader needs that is not the URI itself, which used to be one directory name and
    // is now a RESOLVED BASE - a path on desktop, a jar: URI inside an Android APK - plus how an
    // image is to be TREATED. The two halves of that answer arrive from opposite
    // directions and meet here: TextureSettings is the player's, held as a LIVE REFERENCE into
    // UserSettings so a settings change is picked up by the next load with nothing to push, while
    // TextureKind is the author's and belongs to one resource, so it is spliced in per resource
    // (WithTextureKind) rather than carried by the level-wide context.
    //
    // Both are optional by construction: a context built without them loads exactly the way
    // everything did before, since a null TextureSettings resolves to Auto, and Auto is what the
    // planner would have chosen anyway.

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

        /// <summary> What the author said the image being loaded is. </summary>
        public readonly TextureKind TextureKind;

        public ResourceContext(string levelBase)
        {
            LevelBase = levelBase;
            TextureSettings = null;
            TextureKind = TextureKind.Auto;
        }

        public ResourceContext(string levelBase, TexturesGraphicsSettings textureSettings)
        {
            LevelBase = levelBase;
            TextureSettings = textureSettings;
            TextureKind = TextureKind.Auto;
        }

        private ResourceContext(string levelBase, TexturesGraphicsSettings textureSettings,
            TextureKind textureKind)
        {
            LevelBase = levelBase;
            TextureSettings = textureSettings;
            TextureKind = textureKind;
        }

        /// <summary> The same context, for loading one image the author classified. </summary>
        public ResourceContext WithTextureKind(TextureKind textureKind)
            => new(LevelBase, TextureSettings, textureKind);

        public bool IsValid() => !string.IsNullOrWhiteSpace(LevelBase);
        public bool IsNotValid() => string.IsNullOrWhiteSpace(LevelBase);
    }
}