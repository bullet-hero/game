using System;
using System.Collections.Generic;

namespace BH.Services.Shared.Cloud
{
    /// <summary> Whether a cloud store can be used right now, and if not, why. </summary>
    public enum CloudStoreState
    {
        /// <summary> The client behind the store is not running. </summary>
        Unavailable = 0,

        /// <summary> The client runs, but cloud saves are off for the account or the game. </summary>
        Disabled = 1,

        Available = 2
    }

    // Synchronous on purpose: the Steam calls are, and the final push runs inside the quit path where
    // nothing awaits. Why: Docs/Architecture/CLOUD_SAVES.md

    /// <summary> A per-account file store the game mirrors its saves into. Names are
    /// <see cref="CloudPaths"/>' cloud names. No member throws. </summary>
    public interface ICloudStore
    {
        CloudStoreState State { get; }

        /// <summary> Whether the store may be read and written right now. </summary>
        bool IsAvailable { get; }

        long QuotaRemainingBytes { get; }

        /// <summary> Raised on the main thread while the client is still up and about to go down:
        /// the last moment anything can be written. </summary>
        event Action Closing;

        IReadOnlyList<CloudFileInfo> List();

        /// <summary> The file's bytes, or null when it is absent or unreadable. </summary>
        byte[] Read(string name);

        bool Write(string name, byte[] bytes);

        bool Delete(string name);
    }
}