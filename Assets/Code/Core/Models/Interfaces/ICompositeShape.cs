using System.Collections.Generic;
using BH.Core.Models.States;

namespace BH.Core.Models.Interfaces
{
    public interface ICompositeShape
    {
        public IReadOnlyList<TriangleShapeState> Triangles { get; }
    }
}