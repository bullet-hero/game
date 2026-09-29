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

        /// <summary> Why it failed, for the log; null on success. </summary>
        public readonly string Error;

        /// <summary> Built from its parts. </summary>
        public WorkshopPublishResult(bool success, ulong fileId, bool created, bool needsAgreement, string error)
        {
            Success = success;
            FileId = fileId;
            Created = created;
            NeedsAgreement = needsAgreement;
            Error = error;
        }

        /// <summary> A failure with a reason. </summary>
        public static WorkshopPublishResult Failed(string error) => new(false, 0, false, false, error);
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
                : UniTask.FromResult(WorkshopPublishResult.Failed("This build has no Steam integration."));
    }
}
