using System.Collections.Generic;
using Core.Models.Values;

namespace Core.Models.Interfaces
{
    public interface ICompositeColliderShape
    {
        public IReadOnlyList<TriangleColliderState> Triangles { get; }
    }
}