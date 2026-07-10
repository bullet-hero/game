using System;

namespace BH.Shared.Spatial
{
    public struct SpatialHash32 : IEquatable<SpatialHash32>
    {
        internal uint _data;

        public uint Data
        {
            get => _data;
            set => _data = value;
        }

        public SpatialHash32(uint data)
        {
            _data = data;
        }

        public bool Equals(SpatialHash32 other) => _data == other._data;

        public override bool Equals(object obj) => obj is SpatialHash32 other && Equals(other);

        public override int GetHashCode() => (int)_data;
    }
}