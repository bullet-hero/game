using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace BH.Services.Shared.Steam
{
    /// <summary> Who may see a published Workshop item. </summary>
    public enum WorkshopVisibility
    {
        /// <summary> Everyone. </summary>
        Public = 0,

        /// <summary> The author's Steam friends. </summary>
        FriendsOnly = 1,

        /// <summary> The author alone - how an item is checked before it is shown. </summary>
        Private = 2,
    }

    /// <summary> What kind of content a Workshop item carries. One Steam item kind, two on disk. </summary>
    public enum WorkshopItemContent
    {
        /// <summary> A level folder. </summary>
        Level = 0,

        /// <summary> A resource collection folder. </summary>
        Collection = 1,
    }

    // THE STEAM CONTENT DESCRIPTORS, as a mask the author ticks right before an upload. They are
    // Steam's own vocabulary (EUGCContentDescriptorID) and are sent with every publish, never stored in
    // the level: the item's page on Steam is where they live, and a level copied to somebody else must
    // not carry the first author's answers into the second author's upload.

    /// <summary> What a Workshop item's content includes, in Steam's own terms. </summary>
    [Flags]
    public enum WorkshopContentDescriptors
    {
        /// <summary> Nothing that needs a warning. </summary>
        None = 0,

        /// <summary> General mature content (AnyMatureContent). </summary>
        MatureContent = 1 << 0,

        /// <summary> Frequent violence or gore. </summary>
        ViolenceOrGore = 1 << 1,

        /// <summary> Some nudity or sexual content (NudityOrSexualContent). </summary>
        SomeNudity = 1 << 2,

        /// <summary> Frequent nudity or sexual content (GratuitousSexualContent). </summary>
        FrequentNudity = 1 << 3,

        /// <summary> Adult-only sexual content. </summary>
        AdultOnlySexualContent = 1 << 4,
    }

    /// <summary> Why a publish failed, as a reason the client can explain in its own language. The
    /// result's Error carries the technical detail beside it. </summary>
    public enum WorkshopFailure
    {
        /// <summary> Not a failure. </summary>
        None = 0,

        /// <summary> Anything the other members do not name. </summary>
        Other = 1,

        /// <summary> This build has no Steam integration. </summary>
        Unavailable = 2,

        /// <summary> The Steam client is not running or did not initialize. </summary>
        SteamNotRunning = 3,

        /// <summary> The author cancelled. </summary>
        Cancelled = 4,

        /// <summary> A protected level, which never leaves the device. </summary>
        Protected = 5,

        /// <summary> A collection of media alone. </summary>
        MediaOnly = 6,

        /// <summary> The content could not be copied into the staging folder. </summary>
        Staging = 7,

        /// <summary> The request breaks one of Steam's own limits (title, description, preview, tags). </summary>
        InvalidRequest = 8,

        /// <summary> The item to update belongs to another Steam account. </summary>
        NotOwner = 9,

        /// <summary> Steam's AccessDenied: no license for the game, or a Workshop restriction on the account. </summary>
        AccessDenied = 10,

        /// <summary> Steam's InvalidParam: the game's Workshop is not set up to take uploads. </summary>
        InvalidParam = 11,

        /// <summary> Steam's LimitExceeded: the account's Workshop storage is full. </summary>
        LimitExceeded = 12,

        /// <summary> Steam could not be reached or timed out. </summary>
        Connection = 13,
    }

    /// <summary> Everything a publish needs, decided before Steam is asked anything. </summary>
    public sealed class WorkshopPublishRequest
    {
        /// <summary> Our own identity of the content - LevelId or CollectionId - which finds the item to
        /// update. Never Steam's published file id. </summary>
        public string Bhid;

        /// <summary> Level or collection. </summary>
        public WorkshopItemContent Content;

        /// <summary> The staged folder to upload - never the live one. </summary>
        public string ContentFolder;

        /// <summary> A png or jpg of at most 1 MB, or null for none. </summary>
        public string PreviewFile;

        /// <summary> At most 128 characters. </summary>
        public string Title;

        /// <summary> At most 8000 characters. </summary>
        public string Description;

        /// <summary> What this update changed; shown on the item's change notes. </summary>
        public string ChangeLog;

        /// <summary> Who may see it. </summary>
        public WorkshopVisibility Visibility;

        /// <summary> Which resource families a collection carries, by their tag names ("prefabs",
        /// "themes"...; media is not a family). Empty for a level. The Steam side turns these and <see cref="Content"/> into
        /// tags (Specifics.Shared's WorkshopTags), since tags are a Steam vocabulary. </summary>
        public List<string> ContentKinds = new();

        /// <summary> The model generation the content was written at, so a client can tell an item it
        /// cannot open before downloading it. </summary>
        public int Generation;

        /// <summary> The content descriptors ticked for this upload. Every publish sends the full set,
        /// so an unticked one is removed from an existing item. </summary>
        public WorkshopContentDescriptors Descriptors;
    }

    /// <summary> How a publish ended. </summary>
    public readonly struct WorkshopPublishResult
    {
        /// <summary> Whether the item now holds the content. </summary>
        public readonly bool Success;

        /// <summary> Steam's published file id of the item - created or updated. </summary>
        public readonly ulong FileId;

        /// <summary> True when this publish created the item rather than updating it. </summary>
        public readonly bool Created;

        /// <summary> The author has not accepted the Workshop legal agreement: the item exists but stays
        /// hidden until they do. Success is still success. </summary>
        public readonly bool NeedsAgreement;

        /// <summary> What went wrong in client terms: what was sent and what Steam answered. English, for
        /// the log and for the author to quote; null on success. </summary>
        public readonly string Error;

        /// <summary> Why it failed, as a reason the client explains; None on success. </summary>
        public readonly WorkshopFailure Failure;

        /// <summary> Something that did not land although the item did - the content descriptors, which
        /// go up in an update of their own. Null when everything landed. </summary>
        public readonly string Warning;

        /// <summary> Built from its parts. </summary>
        public WorkshopPublishResult(bool success, ulong fileId, bool created, bool needsAgreement, string error,
            WorkshopFailure failure = WorkshopFailure.None, string warning = null)
        {
            Success = success;
            FileId = fileId;
            Created = created;
            NeedsAgreement = needsAgreement;
            Error = error;
            Failure = success ? WorkshopFailure.None : failure == WorkshopFailure.None ? WorkshopFailure.Other : failure;
            Warning = warning;
        }

        /// <summary> A failure with a reason and its detail. </summary>
        public static WorkshopPublishResult Failed(WorkshopFailure failure, string error)
            => new(false, 0, false, false, error, failure);

        /// <summary> The item's public page on the Steam Community. </summary>
        public string PageUrl => "https://steamcommunity.com/sharedfiles/filedetails/?id=" + FileId;
    }

    // THE UPLOAD HALF OF THE STEAM SEAM, for SteamWorkshopSourceProvider's reason exactly: Specifics.Steam
    // compiles only under BH_BUILD_STEAM, so nothing here may name it, and it installs itself into these
    // delegates on startup. A build with no Steam integration never sets them, and every caller asks
    // IsAvailable first - the publish controls are simply not offered there.

    /// <summary> Publishes levels and collections to the Steam Workshop, in the builds that can. </summary>
    public static class SteamWorkshopPublisher
    {
        /// <summary> Installed by `Specifics.Steam`. Null in every build shipping no Steam integration. </summary>
        public static Func<WorkshopPublishRequest, IProgress<float>, CancellationToken, UniTask<WorkshopPublishResult>> Publisher;

        /// <summary> Installed by `Specifics.Steam`: opens the item's page in the Steam overlay. </summary>
        public static Action<ulong> OpenItemPage;

        /// <summary> Whether this build can publish at all. </summary>
        public static bool IsAvailable => Publisher != null;

        /// <summary> Publishes, or fails with a reason when this build cannot. </summary>
        public static UniTask<WorkshopPublishResult> PublishAsync(WorkshopPublishRequest request,
            IProgress<float> progress, CancellationToken token)
            => Publisher != null
                ? Publisher(request, progress, token)
                : UniTask.FromResult(WorkshopPublishResult.Failed(WorkshopFailure.Unavailable,
                    "This build has no Steam integration."));
    }
}
