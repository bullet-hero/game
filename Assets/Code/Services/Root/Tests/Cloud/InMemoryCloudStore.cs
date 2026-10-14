using System;
using System.Collections.Generic;
using System.Linq;
using BH.Services.Shared.Cloud;

namespace BH.Services.Root.Tests.Cloud
{
    // Steam's measured limits: a zero-byte write is refused, and a name past CloudPaths.MaxNameLength is
    // listed cut short.

    /// <summary> An <see cref="ICloudStore"/> over a dictionary, one per simulated account. </summary>
    internal sealed class InMemoryCloudStore : ICloudStore
    {
        private readonly Dictionary<string, (byte[] Bytes, DateTime ModifiedUtc)> _files =
            new(CloudPaths.Comparer);

        private DateTime _clock = DateTime.MinValue;

        public CloudStoreState State { get; set; } = CloudStoreState.Available;
        public bool IsAvailable => State == CloudStoreState.Available;
        public long QuotaRemainingBytes { get; set; } = long.MaxValue;

        /// <summary> Every name a write landed on, in order. </summary>
        public readonly List<string> Writes = new();

        public event Action Closing;

        public void RaiseClosing() => Closing?.Invoke();

        public IReadOnlyList<CloudFileInfo> List() =>
            _files.Select(f => new CloudFileInfo(
                f.Key.Length > CloudPaths.MaxNameLength ? f.Key.Substring(0, CloudPaths.MaxNameLength) : f.Key,
                f.Value.Bytes.Length, f.Value.ModifiedUtc)).ToList();

        public byte[] Read(string name) => _files.TryGetValue(name, out var file) ? file.Bytes.ToArray() : null;

        public bool Write(string name, byte[] bytes)
        {
            if (!IsAvailable || bytes.Length == 0 || bytes.Length > QuotaRemainingBytes) return false;

            // The wall clock, kept strictly increasing, so it compares with local file times.
            _clock = DateTime.UtcNow > _clock ? DateTime.UtcNow : _clock.AddTicks(1);
            _files[name] = (bytes.ToArray(), _clock);
            Writes.Add(name);
            return true;
        }

        public bool Delete(string name) => IsAvailable && _files.Remove(name);

        /// <summary> Overwrites a file as another build would, without going through the game. </summary>
        public void Put(string name, byte[] bytes, DateTime modifiedUtc) => _files[name] = (bytes, modifiedUtc);
    }
}
