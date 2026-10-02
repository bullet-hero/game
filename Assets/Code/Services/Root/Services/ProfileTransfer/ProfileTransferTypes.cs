using System;
using System.IO;
using BH.SDK.Models.Profile;
using BH.SDK.Services.Profile;

namespace BH.Services.Root.Services.ProfileTransfer
{
    /// <summary> How an import treats what the profile already holds. </summary>
    public enum ProfileImportMode
    {
        /// <summary> Each selected category is emptied and replaced by the archive's. </summary>
        Replace = 0,

        /// <summary> Levels are added or replaced by newer copies, statistics merged, the rest added. </summary>
        Merge = 1,
    }

    /// <summary> What the player picked in the transfer window. </summary>
    public sealed class ProfileTransferChoice
    {
        public ProfileTransferChoice(ProfileCategory categories, ProfileImportMode mode, bool saveBackupToFolder)
        {
            Categories = categories;
            Mode = mode;
            SaveBackupToFolder = saveBackupToFolder;
        }

        /// <summary> The ticked categories. </summary>
        public ProfileCategory Categories { get; }

        /// <summary> Replace or merge; ignored by an export. </summary>
        public ProfileImportMode Mode { get; }

        /// <summary> Whether the pre-import backup is also saved to a folder the player picks. </summary>
        public bool SaveBackupToFolder { get; }
    }

    /// <summary> What a merge will do, computed before anything is written - what the risk window names. </summary>
    public sealed class ProfileMergeSummary
    {
        /// <summary> Levels the profile did not have. </summary>
        public int LevelsAdded { get; internal set; }

        /// <summary> Local levels replaced whole by a newer incoming copy. </summary>
        public int LevelsReplaced { get; internal set; }

        /// <summary> Incoming levels skipped because the local copy is as new or newer. </summary>
        public int LevelsKept { get; internal set; }

        /// <summary> Library, autosave and report files added. </summary>
        public int FilesAdded { get; internal set; }

        /// <summary> Library, autosave and report files skipped because a local one has the same path. </summary>
        public int FilesKept { get; internal set; }

        /// <summary> Whether statistics are merged. </summary>
        public bool Statistics { get; internal set; }

        /// <summary> Whether settings are replaced. </summary>
        public bool Settings { get; internal set; }
    }

    /// <summary> A picked archive, open and peeked, waiting for the player's choice. </summary>
    public sealed class ProfileImportSession : IDisposable
    {
        /// <summary> The picked file could not be opened or read at all - a failure, not a refusal. </summary>
        public static readonly ProfileImportSession Failed = new(null, null, isBackup: false);

        /// <summary> Whether this is <see cref="Failed"/>. </summary>
        public bool IsFailed => Peek == null;

        internal ProfileImportSession(Stream stream, ProfilePeek peek, bool isBackup)
        {
            Stream = stream;
            Peek = peek;
            IsBackup = isBackup;
        }

        internal Stream Stream { get; }

        /// <summary> What the archive's directory and manifest say. </summary>
        public ProfilePeek Peek { get; }

        /// <summary> Whether this is the profile's own backup being restored. </summary>
        public bool IsBackup { get; }

        public void Dispose() => Stream?.Dispose();
    }

    /// <summary> How a transfer ended. </summary>
    public enum ProfileTransferResult
    {
        /// <summary> Done. </summary>
        Done = 0,

        /// <summary> The player backed out - a picker or a window was cancelled. </summary>
        Cancelled = 1,

        /// <summary> Another write holds the busy slot. </summary>
        Busy = 2,

        /// <summary> The archive was refused; <see cref="ProfileTransferOutcome.Refusal"/> says why. </summary>
        Refused = 3,

        /// <summary> Something failed while working; nothing was changed. </summary>
        Failed = 4,
    }

    /// <summary> The result of an export, an import or a restore. </summary>
    public readonly struct ProfileTransferOutcome
    {
        private ProfileTransferOutcome(ProfileTransferResult result, ProfileReadResult refusal, int files,
            long bytes, ProfileMergeSummary summary, string gameVersion)
        {
            Result = result;
            Refusal = refusal;
            Files = files;
            Bytes = bytes;
            Summary = summary;
            GameVersion = gameVersion;
        }

        public ProfileTransferResult Result { get; }

        /// <summary> Why an archive was refused. </summary>
        public ProfileReadResult Refusal { get; }

        /// <summary> Files written or placed. </summary>
        public int Files { get; }

        /// <summary> Bytes written. </summary>
        public long Bytes { get; }

        /// <summary> What a merge did; null for an export or a replace. </summary>
        public ProfileMergeSummary Summary { get; }

        /// <summary> The archive's game version, for "update the game". </summary>
        public string GameVersion { get; }

        public static ProfileTransferOutcome Of(ProfileTransferResult result) =>
            new(result, ProfileReadResult.Ok, 0, 0, null, null);

        public static ProfileTransferOutcome Refused(ProfileReadResult refusal, string gameVersion = null) =>
            new(ProfileTransferResult.Refused, refusal, 0, 0, null, gameVersion);

        public static ProfileTransferOutcome Written(int files, long bytes) =>
            new(ProfileTransferResult.Done, ProfileReadResult.Ok, files, bytes, null, null);

        public static ProfileTransferOutcome Imported(int files, ProfileMergeSummary summary) =>
            new(ProfileTransferResult.Done, ProfileReadResult.Ok, files, 0, summary, null);
    }
}
