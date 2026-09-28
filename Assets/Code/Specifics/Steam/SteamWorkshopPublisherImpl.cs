using System;
using System.IO;
using System.Threading;
using BH.Services.Shared.Steam;
using BH.Shared.Logging;
using BH.Specifics.Shared.Steam;
using Cysharp.Threading.Tasks;
using Steamworks;
using Steamworks.Ugc;

namespace BH.Specifics.Steam
{
    // THE STEAM HALF OF A WORKSHOP UPLOAD. Everything that is not Steam - grading, staging a clean copy,
    // the title and the preview - happened in Services.GameEditor's WorkshopPublishService before the
    // request got here; this finds the item, fills an editor and submits it.
    //
    // IDENTITY IS OURS, NOT STEAM'S. The item to update is found by its `bhid` key-value tag among the
    // items THIS user published, never by a published file id kept in a model: a file id stored in a
    // level would travel with every copy of it, and a copy published by somebody else would then try to
    // update the original. Found means update, not found means create - so a second press is an update
    // and never a duplicate.
    //
    // OWNERSHIP IS CHECKED ANYWAY, although the query already asks for this user's items: an update of
    // somebody else's item is refused by Steam as an opaque access error, and refused here with a reason.
    //
    // AN ITEM NEEDING THE LEGAL AGREEMENT IS A SUCCESS. The upload landed and the item exists; it stays
    // hidden until the author accepts the agreement on its page, which the caller opens in the overlay.
    //
    // NOTHING HERE IS COVERED BY A TEST - it is a live client throughout. The limits and the tag
    // vocabulary are Specifics.Shared's WorkshopRequestValidator and WorkshopTags, which are.

    /// <summary> Publishes levels and collections to the Steam Workshop. </summary>
    public static class SteamWorkshopPublisherImpl
    {
        private const int MaxOwnedPages = 20;

        /// <summary> Creates or updates the item <paramref name="request"/> describes. </summary>
        public static async UniTask<WorkshopPublishResult> PublishAsync(WorkshopPublishRequest request,
            IProgress<float> progress, CancellationToken token)
        {
            if (!SteamRuntime.IsRunning)
                return WorkshopPublishResult.Failed("Steam is not running.");

            var isCollection = request.Content == WorkshopItemContent.Collection;
            var tags = WorkshopTags.For(isCollection, request.ContentKinds);
            var title = WorkshopRequestValidator.FitTitle(request.Title);
            var description = WorkshopRequestValidator.FitDescription(request.Description ?? string.Empty);
            var preview = request.PreviewFile;
            var previewBytes = !string.IsNullOrEmpty(preview) && File.Exists(preview) ? new FileInfo(preview).Length : 0;
            if (previewBytes == 0) preview = null;
            var files = Directory.Exists(request.ContentFolder)
                ? Directory.GetFiles(request.ContentFolder, "*", SearchOption.AllDirectories).Length
                : 0;

            var problems = WorkshopRequestValidator.Validate(request.Bhid, title, description, preview, previewBytes,
                tags, files);
            if (problems.Count > 0)
                return WorkshopPublishResult.Failed("The item cannot be submitted: " + string.Join(", ", problems));

            try
            {
                var existing = await FindOwnedAsync(request.Bhid, token);
                if (existing.HasValue && existing.Value.Owner.Id.Value != SteamClient.SteamId.Value)
                    return WorkshopPublishResult.Failed("This item belongs to another author - publish it as a new one.");

                var editor = existing.HasValue ? new Editor(existing.Value.Id) : Editor.NewCommunityFile;
                editor = editor
                    .WithTitle(title)
                    .WithDescription(description)
                    .WithContent(new DirectoryInfo(request.ContentFolder))
                    .WithChangeLog(request.ChangeLog ?? string.Empty);

                if (preview != null) editor = editor.WithPreviewFile(preview);
                editor = request.Visibility switch
                {
                    WorkshopVisibility.Public => editor.WithPublicVisibility(),
                    WorkshopVisibility.FriendsOnly => editor.WithFriendsOnlyVisibility(),
                    _ => editor.WithPrivateVisibility(),
                };

                foreach (var tag in tags) editor = editor.WithTag(tag);
                foreach (var pair in WorkshopTags.KeyValues(isCollection, request.Bhid, request.Generation))
                {
                    // An update keeps the old key-values unless they are removed first, and a key may
                    // hold several values - `mg` would then answer two generations at once.
                    if (existing.HasValue) editor = editor.RemoveKeyValueTags(pair.Key);
                    editor = editor.AddKeyValueTag(pair.Key, pair.Value);
                }

                var result = await SteamRuntime.AwaitPumped(editor.SubmitAsync(progress, null), token);
                if (!result.Success)
                    return WorkshopPublishResult.Failed($"Steam refused the item: {result.Result}.");

                return new WorkshopPublishResult(true, result.FileId.Value, !existing.HasValue,
                    result.NeedsWorkshopAgreement, null);
            }
            catch (OperationCanceledException)
            {
                return WorkshopPublishResult.Failed("Publishing was cancelled.");
            }
            catch (Exception exception)
            {
                BHLogger.LogError($"Workshop publish failed: {exception}");
                return WorkshopPublishResult.Failed(exception.Message);
            }
        }

        /// <summary> Opens an item's page in the Steam overlay - where its legal agreement is accepted. </summary>
        public static void OpenItemPage(ulong fileId)
            => SteamFriends.OpenWebOverlay($"steam://url/CommunityFilePage/{fileId}");

        // THIS user's item carrying this `bhid`, or none. Paged, since the query answers a page at a
        // time; the guard is a bound on a runaway walk, not a limit on how much an author may publish.
        private static async UniTask<Item?> FindOwnedAsync(string bhid, CancellationToken token)
        {
            for (var page = 1; page <= MaxOwnedPages; page++)
            {
                var query = Query.Items
                    .WhereUserPublished(SteamClient.SteamId)
                    .AddRequiredKeyValueTag(WorkshopTags.KeyBhid, bhid)
                    .WithKeyValueTags(true);

                var result = await SteamRuntime.AwaitPumped(query.GetPageAsync(page), token);
                if (result == null)
                    throw new InvalidOperationException("Steam refused to list this author's items.");

                using var value = result.Value;
                if (value.ResultCount == 0) return null;

                foreach (var item in value.Entries)
                    if (item.KeyValueTags != null && item.KeyValueTags.TryGetValue(WorkshopTags.KeyBhid, out var id)
                        && string.Equals(id, bhid, StringComparison.OrdinalIgnoreCase))
                        return item;

                if (page * value.ResultCount >= value.TotalCount) return null;
            }

            return null;
        }
    }
}
