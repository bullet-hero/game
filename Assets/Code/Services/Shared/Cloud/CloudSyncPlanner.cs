using System;

namespace BH.Services.Shared.Cloud
{
    /// <summary> How a synced file reconciles when both sides changed it. </summary>
    public enum CloudFileKind
    {
        /// <summary> The newer side wins whole; also every library file. </summary>
        Settings = 0,

        /// <summary> Both sides merge, counter by counter; a delete travels. </summary>
        Statistics = 1
    }

    /// <summary> What to do with one cloud name. </summary>
    public enum CloudSyncAction
    {
        Nothing = 0,

        /// <summary> Local overwrites the cloud. </summary>
        Push = 1,

        /// <summary> The cloud overwrites local. </summary>
        Pull = 2,

        /// <summary> Both are merged and the result written to both. </summary>
        Merge = 3,

        /// <summary> The cloud copy is from a newer build: neither read nor overwritten. </summary>
        Refuse = 4,

        /// <summary> Deleted here and unchanged in the cloud since: the cloud copy goes too. </summary>
        DeleteCloud = 5,

        /// <summary> Deleted in the cloud and unchanged here since: the local copy goes too. </summary>
        DeleteLocal = 6
    }

    /// <summary> One name's three-way state: what each side holds now and held after the last
    /// sync. </summary>
    public readonly struct CloudSyncInput
    {
        public readonly CloudFileKind Kind;

        /// <summary> Hash of the local file, null when absent. </summary>
        public readonly string Local;

        /// <summary> Hash of the cloud file, null when absent. </summary>
        public readonly string Cloud;

        /// <summary> What the last sync recorded, null when the name never synced on this machine. </summary>
        public readonly CloudFileHashes Recorded;

        public readonly DateTime LocalModifiedUtc;
        public readonly DateTime CloudModifiedUtc;

        /// <summary> Whether the cloud file carries a generation newer than this build's. </summary>
        public readonly bool CloudIsNewer;

        public CloudSyncInput(CloudFileKind kind, string local, string cloud, CloudFileHashes recorded,
            DateTime localModifiedUtc, DateTime cloudModifiedUtc, bool cloudIsNewer)
        {
            Kind = kind;
            Local = local;
            Cloud = cloud;
            Recorded = recorded;
            LocalModifiedUtc = localModifiedUtc;
            CloudModifiedUtc = cloudModifiedUtc;
            CloudIsNewer = cloudIsNewer;
        }
    }

    // A delete travels for statistics alone (clearing them is the player's act), and only three-way: the
    // other side unchanged since the last sync. Any other file a side lost is restored from the other.

    /// <summary> Decides, per cloud name, which side wins. Pure. </summary>
    public static class CloudSyncPlanner
    {
        public static CloudSyncAction Plan(in CloudSyncInput input)
        {
            if (input.CloudIsNewer) return CloudSyncAction.Refuse;

            var local = input.Local;
            var cloud = input.Cloud;
            if (local == null && cloud == null) return CloudSyncAction.Nothing;

            var localChanged = !string.Equals(local, input.Recorded?.Local, StringComparison.Ordinal);
            var cloudChanged = !string.Equals(cloud, input.Recorded?.Cloud, StringComparison.Ordinal);
            if (!localChanged && !cloudChanged) return CloudSyncAction.Nothing;

            // A delete loses to anything the other side did since: new play is kept, not cleared with it.
            var deletes = input.Kind == CloudFileKind.Statistics;
            if (local == null)
                return deletes && input.Recorded?.Local != null && !cloudChanged
                    ? CloudSyncAction.DeleteCloud
                    : CloudSyncAction.Pull;
            if (cloud == null)
                return deletes && input.Recorded?.Cloud != null && !localChanged
                    ? CloudSyncAction.DeleteLocal
                    : CloudSyncAction.Push;
            if (!cloudChanged) return CloudSyncAction.Push;
            if (!localChanged) return CloudSyncAction.Pull;

            // Both changed since the last sync, or this machine never synced the name.
            if (string.Equals(local, cloud, StringComparison.Ordinal)) return CloudSyncAction.Nothing;
            if (input.Kind == CloudFileKind.Statistics) return CloudSyncAction.Merge;

            return input.CloudModifiedUtc > input.LocalModifiedUtc ? CloudSyncAction.Pull : CloudSyncAction.Push;
        }

        /// <summary> Decides one level, a whole folder at once. </summary>
        public static CloudLevelAction PlanLevel(in CloudLevelInput input)
        {
            if (input.DeletedHere) return CloudLevelAction.Tombstone;
            if (input.CloudDeleted)
                return input.Local != null ? CloudLevelAction.DeleteLocal : CloudLevelAction.Nothing;

            var local = input.Local;
            var cloud = input.Cloud;
            if (local == null && cloud == null) return CloudLevelAction.Nothing;
            if (cloud == null) return CloudLevelAction.Push;
            if (local == null) return CloudLevelAction.Pull;

            var localChanged = !string.Equals(local, input.Recorded?.Local, StringComparison.Ordinal);
            var cloudChanged = !string.Equals(cloud, input.Recorded?.Cloud, StringComparison.Ordinal);
            if (!localChanged && !cloudChanged) return CloudLevelAction.Nothing;
            if (!cloudChanged) return CloudLevelAction.Push;
            if (!localChanged) return CloudLevelAction.Pull;

            // Both changed, or this machine never synced the level: the newer level document wins whole.
            // The same document time on both sides is the same level reached twice (a profile import).
            if (input.CloudModifiedUtc == input.LocalModifiedUtc) return CloudLevelAction.Nothing;
            return input.CloudModifiedUtc > input.LocalModifiedUtc ? CloudLevelAction.Pull : CloudLevelAction.Push;
        }
    }

    /// <summary> What to do with one level. </summary>
    public enum CloudLevelAction
    {
        /// <summary> Record what both sides hold. </summary>
        Nothing = 0,

        /// <summary> Every local file of the level replaces the cloud's. </summary>
        Push = 1,

        /// <summary> The cloud's files replace the local folder, which is backed up first. </summary>
        Pull = 2,

        /// <summary> The cloud carries a tombstone: the local folder is backed up and deleted. </summary>
        DeleteLocal = 3,

        /// <summary> Deleted here: the cloud's files go and its entry becomes a tombstone. </summary>
        Tombstone = 4
    }

    /// <summary> One level's three-way state. </summary>
    public readonly struct CloudLevelInput
    {
        /// <summary> Fingerprint of the local folder, null when this machine has no copy. </summary>
        public readonly string Local;

        /// <summary> Fingerprint of the cloud's files, null when the cloud has no live copy. </summary>
        public readonly string Cloud;

        public readonly CloudFileHashes Recorded;
        public readonly DateTime LocalModifiedUtc;
        public readonly DateTime CloudModifiedUtc;

        /// <summary> Whether the cloud's entry is a tombstone. </summary>
        public readonly bool CloudDeleted;

        /// <summary> Whether the player deleted the level on this machine since the last sync. </summary>
        public readonly bool DeletedHere;

        public CloudLevelInput(string local, string cloud, CloudFileHashes recorded, DateTime localModifiedUtc,
            DateTime cloudModifiedUtc, bool cloudDeleted, bool deletedHere)
        {
            Local = local;
            Cloud = cloud;
            Recorded = recorded;
            LocalModifiedUtc = localModifiedUtc;
            CloudModifiedUtc = cloudModifiedUtc;
            CloudDeleted = cloudDeleted;
            DeletedHere = deletedHere;
        }
    }
}