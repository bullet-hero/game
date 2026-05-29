using System.Collections.Generic;
using BH.Core.Models.States;

namespace BH.Core.Models.Interfaces
{
    public interface ICompositeColliderShape
    {
        public IReadOnlyList<TriangleColliderState> Triangles { get; }
    }
}