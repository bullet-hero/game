using System.Collections.Generic;

namespace BH.Specifics.Shared.Storage
{
    // A DOCUMENT PROVIDER WANTS A MIME TYPE TO CREATE A FILE, and Android's own `MimeTypeMap` is the
    // obvious place to get one - which is exactly why it is not used here. That map is the DEVICE's,
    // it differs between OEM builds, and it answers null for plenty of ordinary extensions, at which
    // point the provider picks a type of its own and appends a second extension to the name the
    // author chose (`level.json.txt` is the classic). A level folder's file names are content this
    // project promises to keep readable by other tools, so the names have to survive the round trip.
    //
    // So the table is OURS and it is short: every extension a level folder can actually contain,
    // plus the packaging ones, plus a fallback. `application/octet-stream` is what an unknown
    // extension gets, and providers leave a name alone under it.
    //
    // Nothing here is a decision about how a file is READ - that is `TextureLoadPlanner`'s and the
    // audio loader's business. This only answers what to tell a content provider at creation.

    /// <summary> MIME types for the file kinds a level folder and an archive can hold. </summary>
    public static class SafMimeTypes
    {
        /// <summary> What an extension nothing here recognises is created as. Providers do not
        /// rewrite a name under it, which is the property that matters. </summary>
        public const string Fallback = "application/octet-stream";

        /// <summary> What a folder is, in the Storage Access Framework's own vocabulary. </summary>
        public const string Directory = "vnd.android.document/directory";

        /// <summary> The MIME type to create a file of this name as. Never null or empty. </summary>
        public static string ForFileName(string fileName)
        {
            if (string.IsNullOrEmpty(fileName)) return Fallback;

            var dot = fileName.LastIndexOf('.');
            if (dot < 0 || dot == fileName.Length - 1) return Fallback;

            return ForExtension(fileName.Substring(dot + 1));
        }

        /// <summary> The MIME type for an extension, with or without its dot. Never null or empty. </summary>
        public static string ForExtension(string extension)
        {
            if (string.IsNullOrEmpty(extension)) return Fallback;
            if (extension[0] == '.') extension = extension.Substring(1);

            switch (extension.ToLowerInvariant())
            {
                // Level documents and everything else this project writes as text.
                case "json": return "application/json";
                case "txt": return "text/plain";
                case "csv": return "text/csv";
                case "md": return "text/markdown";

                // Images a level carries.
                case "png": return "image/png";
                case "jpg":
                case "jpeg": return "image/jpeg";
                case "bmp": return "image/bmp";
                case "gif": return "image/gif";
                case "webp": return "image/webp";

                // Audio a level carries.
                case "ogg": return "audio/ogg";
                case "mp3": return "audio/mpeg";
                case "wav": return "audio/wav";

                // Fonts a level carries.
                case "ttf": return "font/ttf";
                case "otf": return "font/otf";

                // Packaging.
                case "gz": return "application/gzip";
                case "tar": return "application/x-tar";
                case "zip": return "application/zip";
                case "gpg": return "application/pgp-encrypted";
                case "7z": return "application/x-7z-compressed";

                // `.blob` is this project's own binary level format and nothing else's.
                case "blob": return Fallback;

                default: return Fallback;
            }
        }

        /// <summary> The extensions a level archive can arrive as, for a picker's filter. </summary>
        public static string[] ArchiveMimeTypes()
            => new[]
            {
                "application/zip", "application/gzip", "application/x-tar",
                "application/pgp-encrypted", "application/x-7z-compressed", Fallback,
            };

        /// <summary> MIME types for a comma-separated extension list, the shape
        /// <c>FileSystemService.OpenFile</c> takes ("png,jpg,jpeg"). Never null; an empty list
        /// yields a single wildcard, which is what "offer everything" means to a picker. </summary>
        public static string[] ForExtensionsCsv(string extensionsCsv)
        {
            if (string.IsNullOrWhiteSpace(extensionsCsv)) return new[] { "*/*" };

            var parts = extensionsCsv.Split(',');
            var result = new List<string>(parts.Length);
            foreach (var part in parts)
            {
                var trimmed = part.Trim();
                if (trimmed.Length == 0) continue;

                var mime = ForExtension(trimmed);
                if (!result.Contains(mime)) result.Add(mime);
            }

            return result.Count == 0 ? new[] { "*/*" } : result.ToArray();
        }
    }
}