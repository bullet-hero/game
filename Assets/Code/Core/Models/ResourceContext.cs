using BH.SDK.Models.Enums.Resources;
using BH.SDK.Models.SettingGroups.Graphics;

namespace BH.Core.Models
{
    // Everything a loader needs that is not the URI itself, which used to be one directory name and
    // is now also how an image is to be TREATED. The two halves of that answer arrive from opposite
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
        /// <summary> The level folder a LevelPath URI is relative to. </summary>
        public readonly string IdentifierDirectory;

        /// <summary> The player's own texture settings, or null for the defaults. </summary>
        public readonly TexturesGraphicsSettings TextureSettings;

        /// <summary> What the author said the image being loaded is. </summary>
        public readonly TextureKind TextureKind;

        public ResourceContext(string identifierDirectory)
        {
            IdentifierDirectory = identifierDirectory;
            TextureSettings = null;
            TextureKind = TextureKind.Auto;
        }

        public ResourceContext(string identifierDirectory, TexturesGraphicsSettings textureSettings)
        {
            IdentifierDirectory = identifierDirectory;
            TextureSettings = textureSettings;
            TextureKind = TextureKind.Auto;
        }

        private ResourceContext(string identifierDirectory, TexturesGraphicsSettings textureSettings,
            TextureKind textureKind)
        {
            IdentifierDirectory = identifierDirectory;
            TextureSettings = textureSettings;
            TextureKind = textureKind;
        }

        /// <summary> The same context, for loading one image the author classified. </summary>
        public ResourceContext WithTextureKind(TextureKind textureKind)
            => new(IdentifierDirectory, TextureSettings, textureKind);

        public bool IsValid() => !string.IsNullOrWhiteSpace(IdentifierDirectory);
        public bool IsNotValid() => string.IsNullOrWhiteSpace(IdentifierDirectory);
    }
}