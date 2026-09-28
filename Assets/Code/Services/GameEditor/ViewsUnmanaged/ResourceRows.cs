using System.Collections.Generic;
using System.Linq;
using BH.SDK.Models.Enums.Resources;
using BH.SDK.Models.Resources;
using BH.SDK.Utils;

namespace BH.Services.GameEditor.ViewsUnmanaged
{
    /// <summary> What the Library and Collections tabs list about a set of resources: every entry as a
    /// reference, in one fixed kind order, and what a row calls it. </summary>
    public static class ResourceRows
    {
        /// <summary> Every entry of <paramref name="resources"/>, the four data kinds first. </summary>
        public static IEnumerable<ResourceRef> All(LevelResources resources)
        {
            foreach (var id in resources.Prefabs.Keys) yield return ResourceRef.Of(id);
            foreach (var id in resources.Themes.Keys) yield return ResourceRef.Of(id);
            foreach (var id in resources.CompositeShapes.Keys) yield return ResourceRef.Of(id);
            foreach (var id in resources.Effects.Keys) yield return ResourceRef.Of(id);
            foreach (var id in resources.Textures.Keys) yield return ResourceRef.Of(id);
            foreach (var id in resources.Fonts.Keys) yield return ResourceRef.Of(id);
            foreach (var id in resources.Audios.Keys) yield return ResourceRef.Of(id);
        }

        /// <summary> How many entries <paramref name="resources"/> holds, every kind together. </summary>
        public static int Count(LevelResources resources) => All(resources).Count();

        /// <summary> The entry's own name, or its id when it has none. </summary>
        public static string NameOf(LevelResources resources, ResourceRef reference)
        {
            var name = ResourceNaming.DisplayName(resources, reference);
            return string.IsNullOrWhiteSpace(name) ? reference.ToString() : name;
        }

        /// <summary> The localization key naming a kind (`editor_resource-kind_texture`...). </summary>
        public static string KindKey(ResourceType type) => "editor_resource-kind_" + type.ToString().ToLowerInvariant();

        /// <summary> Removes one entry from <paramref name="resources"/>. </summary>
        public static void Remove(LevelResources resources, ResourceRef reference)
        {
            switch (reference.Type)
            {
                case ResourceType.Prefab: resources.Prefabs.Remove(reference.AsPrefab); break;
                case ResourceType.Theme: resources.Themes.Remove(reference.AsTheme); break;
                case ResourceType.Shape: resources.CompositeShapes.Remove(reference.AsShape); break;
                case ResourceType.Effect: resources.Effects.Remove(reference.AsEffect); break;
                case ResourceType.Texture: resources.Textures.Remove(reference.AsTexture); break;
                case ResourceType.Font: resources.Fonts.Remove(reference.AsFont); break;
                case ResourceType.Audio: resources.Audios.Remove(reference.AsAudio); break;
            }
        }
    }
}
