using BH.Core.Services;
using BH.SDK.Models.Primitives.Resources;

namespace BH.Services.GameEditor.Utils
{
    // What a file-backed resource is CALLED, for a search that matches on titles. This is a real gap
    // rather than a convenience: TextureResource, FontResource and AudioResource carry no Name at all
    // - only an id and a list of Sources - which is why the old pickers showed a bare number in the
    // corner of a cell. A number is enough to tell two cells apart when you can see both; it is
    // useless to type into a search box.
    //
    // So the name is the SOURCE FILE's, recovered through the registry the same way FontSelectorView
    // already did it for its rows. The id stays as the subtitle, because it is what the format
    // actually stores and what an author cross-references against the Metadata tab.
    //
    // A resource whose file failed to load has no registry entry at all - it is named as missing
    // rather than throwing the whole picker away, which is the behaviour FontSelectorView documented.

    /// <summary> Human-readable titles for the file-backed resource domains. </summary>
    public static class SearchResourceTitles
    {
        /// <summary>Shown for a resource whose file is not loaded - see this type's own header.</summary>
        public const string NotLoaded = "(not loaded)";

        public static string ForTexture(RegistryManager registries, ResourceManager resources,
            TextureResourceId id)
            => registries.TryGetResourceId_Texture(id, out var resourceId)
                ? FileName(resources.GetUri(resourceId), $"Texture {id.value}")
                : NotLoaded;

        public static string ForFont(RegistryManager registries, ResourceManager resources,
            FontResourceId id)
        {
            if (id.IsGameDefined())
                return registries.Fonts.TryGetFont(id, out var font) ? font.name : $"Font {id.value}";

            return registries.TryGetResourceId_Font(id, out var resourceId)
                ? FileName(resources.GetUri(resourceId), $"Font {id.value}")
                : NotLoaded;
        }

        public static string ForAudio(RegistryManager registries, ResourceManager resources,
            AudioResourceId id)
        {
            if (registries.TryGetResourceId_Audio(id, out var resourceId))
                return FileName(resources.GetUri(resourceId), $"Audio {id.value}");

            return registries.Audios.TryGetClip(id, out var clip) ? clip.name : NotLoaded;
        }

        // The last path segment, without its extension. Both separators are handled because a uri
        // here may have come from a native file picker on Windows or from a level folder read with
        // forward slashes, and a title that still carries half a path is unreadable in a 64px cell.
        private static string FileName(string uri, string fallback)
        {
            if (string.IsNullOrEmpty(uri)) return fallback;

            var start = uri.LastIndexOfAny(new[] { '/', '\\' }) + 1;
            var end = uri.LastIndexOf('.');
            if (end <= start) end = uri.Length;

            var name = uri[start..end];
            return string.IsNullOrEmpty(name) ? fallback : name;
        }
    }
}
