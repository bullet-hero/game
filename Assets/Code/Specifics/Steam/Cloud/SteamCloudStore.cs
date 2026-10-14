using System;
using System.Collections.Generic;
using BH.Services.Shared.Cloud;
using BH.Shared.Logging;
using Steamworks;

namespace BH.Specifics.Steam.Cloud
{
    // The Steam Cloud API, never Auto-Cloud: the game decides per file (merge, Rule 11, the saves gate).
    // Writes land in the client's local cache synchronously and upload after.
    // Docs/Architecture/CLOUD_SAVES.md

    /// <summary> <see cref="ICloudStore"/> over <c>ISteamRemoteStorage</c>. </summary>
    internal sealed class SteamCloudStore : ICloudStore
    {
        public SteamCloudStore() => SteamRuntime.BeforeShutdown += RaiseClosing;

        public CloudStoreState State
        {
            get
            {
                if (!SteamRuntime.IsRunning) return CloudStoreState.Unavailable;

                try
                {
                    return SteamRemoteStorage.IsCloudEnabledForAccount && SteamRemoteStorage.IsCloudEnabledForApp
                        ? CloudStoreState.Available
                        : CloudStoreState.Disabled;
                }
                catch (Exception e)
                {
                    Warn("state", e);
                    return CloudStoreState.Unavailable;
                }
            }
        }

        public bool IsAvailable => State == CloudStoreState.Available;

        public long QuotaRemainingBytes
        {
            get
            {
                try
                {
                    return SteamRuntime.IsRunning ? (long)SteamRemoteStorage.QuotaRemainingBytes : 0;
                }
                catch (Exception e)
                {
                    Warn("quota", e);
                    return 0;
                }
            }
        }

        public event Action Closing;

        public IReadOnlyList<CloudFileInfo> List()
        {
            var files = new List<CloudFileInfo>();
            if (!SteamRuntime.IsRunning) return files;

            try
            {
                foreach (var name in SteamRemoteStorage.Files)
                    files.Add(new CloudFileInfo(name, SteamRemoteStorage.FileSize(name),
                        SteamRemoteStorage.FileTime(name).ToUniversalTime()));
            }
            catch (Exception e)
            {
                Warn("list", e);
            }

            return files;
        }

        public byte[] Read(string name)
        {
            if (!SteamRuntime.IsRunning) return null;

            try
            {
                return SteamRemoteStorage.FileExists(name) ? SteamRemoteStorage.FileRead(name) : null;
            }
            catch (Exception e)
            {
                Warn($"read {name}", e);
                return null;
            }
        }

        public bool Write(string name, byte[] bytes)
        {
            if (!SteamRuntime.IsRunning) return false;

            try
            {
                return SteamRemoteStorage.FileWrite(name, bytes);
            }
            catch (Exception e)
            {
                Warn($"write {name}", e);
                return false;
            }
        }

        public bool Delete(string name)
        {
            if (!SteamRuntime.IsRunning) return false;

            try
            {
                return SteamRemoteStorage.FileDelete(name);
            }
            catch (Exception e)
            {
                Warn($"delete {name}", e);
                return false;
            }
        }

        private void RaiseClosing() => Closing?.Invoke();

        private static void Warn(string what, Exception e) =>
            BHLogger.LogWarning($"Steam Cloud {what} failed ({e.Message})", null, nameof(SteamCloudStore));
    }
}
