using System.Collections.Generic;
using BH.Core.Models.Values;

namespace BH.Core.Models.Interfaces
{
    public interface ICompositeColliderShape
    {
        public IReadOnlyList<TriangleColliderState> Triangles { get; }
    }
}