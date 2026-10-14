using BH.Core.Services;
using BH.SDK.Models.Data;
using BH.SDK.Models.Primitives;

namespace BH.Services.Root.Services
{
    /// <summary> Where a skin's own shapes become meshes - a seam so the skin service is testable without a
    /// render world. </summary>
    public interface IAvatarSkinMeshes
    {
        /// <summary> Builds and registers a mesh for <paramref name="shape"/> under its id. </summary>
        void Add(CompositeShape shape);

        /// <summary> Drops the mesh registered under <paramref name="shapeId"/>. </summary>
        void Remove(ShapeId shapeId);
    }

    /// <summary> The game's own: skin shapes registered like a level's. </summary>
    public sealed class RegistryAvatarSkinMeshes : IAvatarSkinMeshes
    {
        private readonly RegistryManager _registry;

        public RegistryAvatarSkinMeshes(RegistryManager registry) => _registry = registry;

        public void Add(CompositeShape shape) => _registry.AddUserShape(shape);

        public void Remove(ShapeId shapeId) => _registry.RemoveUserShape(shapeId);
    }
}
