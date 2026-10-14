using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using BH.Services.Shared.Storage;
using Newtonsoft.Json;

namespace BH.Services.Shared.Cloud
{
    // TWO hashes per name, not one: a pulled settings file is rewritten with this machine's Graphics and
    // Controls, so the two sides legitimately differ after a sync. "Changed" is per side, against its own.
    // Why three-way: Docs/Architecture/CLOUD_SAVES.md

    /// <summary> The hashes of one name as each side held it after the last sync. </summary>
    public sealed class CloudFileHashes
    {
        /// <summary> SHA-256 of the local file, null when it was absent. </summary>
        [JsonProperty("Local")]
        public string Local { get; set; }

        /// <summary> SHA-256 of the cloud file, null when it was absent. </summary>
        [JsonProperty("Cloud")]
        public string Cloud { get; set; }
    }

    /// <summary> This machine's record of the last sync: per cloud name, what each side held. Kept in
    /// <c>local.json</c>, section <see cref="Section"/>, because it describes this machine only. </summary>
    public sealed class CloudSyncState
    {
        public const string Section = "cloud";

        [JsonProperty("Files")]
        public Dictionary<string, CloudFileHashes> Files { get; set; } = new(CloudPaths.Comparer);

        /// <summary> Per level id (<c>"N"</c> format), what each side held after the last sync. </summary>
        [JsonProperty("Levels")]
        public Dictionary<string, CloudFileHashes> Levels { get; set; } = new(StringComparer.OrdinalIgnoreCase);

        /// <summary> Level ids deleted here whose tombstone has not reached the cloud yet. </summary>
        [JsonProperty("PendingTombstones")]
        public List<string> PendingTombstones { get; set; } = new();

        /// <summary> When a sync last completed, UTC; null before the first. </summary>
        [JsonProperty("LastSyncUtc")]
        public DateTime? LastSyncUtc { get; set; }

        /// <summary> The state as stored, or an empty one. Never throws. </summary>
        public static CloudSyncState Read(LocalSettingsService store)
        {
            var state = store.Get(Section, new CloudSyncState()) ?? new CloudSyncState();
            state.Files = state.Files == null
                ? new Dictionary<string, CloudFileHashes>(CloudPaths.Comparer)
                : new Dictionary<string, CloudFileHashes>(state.Files, CloudPaths.Comparer);
            state.Levels = state.Levels == null
                ? new Dictionary<string, CloudFileHashes>(StringComparer.OrdinalIgnoreCase)
                : new Dictionary<string, CloudFileHashes>(state.Levels, StringComparer.OrdinalIgnoreCase);
            state.PendingTombstones ??= new List<string>();
            return state;
        }

        /// <summary> Writes the state; false when the write failed. </summary>
        public bool Write(LocalSettingsService store) => store.Set(Section, this);

        /// <summary> The hashes recorded for <paramref name="name"/>, or null when it never
        /// synced. </summary>
        public CloudFileHashes Get(string name) => Files.TryGetValue(name, out var hashes) ? hashes : null;

        /// <summary> Records what both sides hold now; forgets the name when both are absent. </summary>
        public void Set(string name, string localHash, string cloudHash)
        {
            if (localHash == null && cloudHash == null)
            {
                Files.Remove(name);
                return;
            }

            Files[name] = new CloudFileHashes { Local = localHash, Cloud = cloudHash };
        }

        /// <summary> Lower-case hex SHA-256 of <paramref name="bytes"/>, or null for null. </summary>
        public static string Hash(byte[] bytes)
        {
            if (bytes == null) return null;

            using var sha = SHA256.Create();
            var digest = sha.ComputeHash(bytes);
            var chars = new char[digest.Length * 2];
            for (var i = 0; i < digest.Length; i++)
            {
                chars[i * 2] = HexDigit(digest[i] >> 4);
                chars[i * 2 + 1] = HexDigit(digest[i] & 0xF);
            }

            return new string(chars);
        }

        private static char HexDigit(int value) => (char)(value < 10 ? '0' + value : 'a' + value - 10);
    }
}