using System;
using System.Collections.Generic;
using System.Linq;

namespace BH.Specifics.Shared.Steam
{
    // STEAM'S LIMITS, CHECKED BEFORE STEAM IS ASKED. A submit Steam refuses fails as an opaque
    // result code after the upload has already started; the same limit checked here fails at once,
    // with a reason the author can act on. The numbers are ISteamUGC's documented ones.

    /// <summary> Why a publish request cannot be submitted. </summary>
    public enum WorkshopRequestProblem
    {
        /// <summary> The item has no identity of ours to find it by. </summary>
        MissingBhid = 0,

        /// <summary> The item has no title. </summary>
        MissingTitle = 1,

        /// <summary> The title is longer than Steam allows. </summary>
        TitleTooLong = 2,

        /// <summary> The description is longer than Steam allows. </summary>
        DescriptionTooLong = 3,

        /// <summary> The preview is larger than Steam allows. </summary>
        PreviewTooLarge = 4,

        /// <summary> The preview is neither a png nor a jpg. </summary>
        PreviewWrongFormat = 5,

        /// <summary> A tag is longer than Steam allows. </summary>
        TagTooLong = 6,

        /// <summary> The staged folder holds nothing. </summary>
        ContentEmpty = 7,

        /// <summary> A collection carries no family of its own, only media. </summary>
        MediaOnly = 8,
    }

    /// <summary> Checks a publish request against Steam's own limits. </summary>
    public static class WorkshopRequestValidator
    {
        /// <summary> k_cchPublishedDocumentTitleMax. </summary>
        public const int MaxTitleLength = 128;

        /// <summary> k_cchPublishedDocumentDescriptionMax. </summary>
        public const int MaxDescriptionLength = 8000;

        /// <summary> The preview limit the Workshop enforces. </summary>
        public const long MaxPreviewBytes = 1024 * 1024;

        /// <summary> k_cchTagListMax per tag. </summary>
        public const int MaxTagLength = 255;

        /// <summary> Every problem with a request; empty when it may be submitted. A null preview is
        /// allowed - the item then goes up without a picture. </summary>
        public static List<WorkshopRequestProblem> Validate(string bhid, string title, string description,
            string previewPath, long previewBytes, IEnumerable<string> tags, int contentFileCount)
        {
            var problems = new List<WorkshopRequestProblem>();

            if (string.IsNullOrWhiteSpace(bhid)) problems.Add(WorkshopRequestProblem.MissingBhid);
            if (string.IsNullOrWhiteSpace(title)) problems.Add(WorkshopRequestProblem.MissingTitle);
            else if (title.Length > MaxTitleLength) problems.Add(WorkshopRequestProblem.TitleTooLong);
            if (description != null && description.Length > MaxDescriptionLength)
                problems.Add(WorkshopRequestProblem.DescriptionTooLong);

            if (!string.IsNullOrEmpty(previewPath))
            {
                if (previewBytes > MaxPreviewBytes) problems.Add(WorkshopRequestProblem.PreviewTooLarge);
                if (!IsPreviewFormat(previewPath)) problems.Add(WorkshopRequestProblem.PreviewWrongFormat);
            }

            var collection = false;
            var family = false;
            if (tags != null)
            {
                foreach (var tag in tags)
                {
                    if (tag == WorkshopTags.Collection) collection = true;
                    else if (tag != null && WorkshopTags.ContentKinds.Contains(tag)) family = true;
                }

                foreach (var tag in tags)
                    if (tag != null && tag.Length > MaxTagLength)
                    {
                        problems.Add(WorkshopRequestProblem.TagTooLong);
                        break;
                    }
            }

            if (collection && !family) problems.Add(WorkshopRequestProblem.MediaOnly);

            if (contentFileCount <= 0) problems.Add(WorkshopRequestProblem.ContentEmpty);
            return problems;
        }

        /// <summary> Cuts a title to the length Steam takes, rather than refusing a long level name. </summary>
        public static string FitTitle(string title)
            => title == null || title.Length <= MaxTitleLength ? title : title.Substring(0, MaxTitleLength);

        /// <summary> Cuts a description to the length Steam takes. </summary>
        public static string FitDescription(string description)
            => description == null || description.Length <= MaxDescriptionLength
                ? description
                : description.Substring(0, MaxDescriptionLength);

        private static bool IsPreviewFormat(string path)
            => path.EndsWith(".png", StringComparison.OrdinalIgnoreCase)
               || path.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase)
               || path.EndsWith(".jpeg", StringComparison.OrdinalIgnoreCase);
    }
}
