using System;

namespace BH.Shared.Spatial
{
    public struct SpatialHash64 : IEquatable<SpatialHash64>
    {
        internal ulong _data;

        public ulong Data
        {
            get => _data;
            set => _data = value;
        }

        public SpatialHash64(ulong data)
        {
            _data = data;
        }

        public bool Equals(SpatialHash64 other) => _data == other._data;
        public override bool Equals(object obj) => obj is SpatialHash64 other && Equals(other);
        public override int GetHashCode() => _data.GetHashCode();
    }
}