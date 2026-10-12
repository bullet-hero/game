using System;
using System.IO;
using BH.Core.Utils;
using BH.SDK.Agent;
using BH.SDK.Models.Enums.Resources;
using BH.Services.Shared.Agent;

namespace BH.Services.GameEditor.Agent
{
    /// <summary> What <c>resource.import</c> checks before the service is called: the kind, the source file
    /// and the name the copy would take. </summary>
    public static class AgentResourceImport
    {
        public const string Texture = "texture";
        public const string Font = "font";
        public const string Audio = "audio";

        /// <summary> The extensions a texture import takes, as the Textures tab's picker offers them. </summary>
        public static readonly string[] TextureExtensions = { ".png", ".jpg", ".jpeg" };

        /// <summary> Throws <c>invalid_params</c> for a bad kind, path or extension, and <c>forbidden</c> when
        /// the copy would land on a file the level already holds. </summary>
        public static void Check(string kind, string path, string levelBase)
        {
            if (!IsKind(kind))
                throw new AgentException(AgentErrorCode.InvalidParams,
                    $"kind must be \"{Texture}\", \"{Font}\" or \"{Audio}\".");

            if (string.IsNullOrWhiteSpace(path) || !Path.IsPathRooted(path))
                throw new AgentException(AgentErrorCode.InvalidParams, "path must be an absolute file path.");

            if (!File.Exists(path))
                throw new AgentException(AgentErrorCode.InvalidParams, $"There is no file at {path}.");

            var extension = Path.GetExtension(path);
            if (!IsAccepted(kind, extension))
                throw new AgentException(AgentErrorCode.InvalidParams,
                    $"A {kind} takes {Accepted(kind)}; {path} has \"{extension}\".");

            if (string.IsNullOrWhiteSpace(levelBase) || !Directory.Exists(levelBase))
                throw new AgentException(AgentErrorCode.Forbidden, "The open level has no folder to import into.");

            if (CopyWouldOverwrite(path, levelBase, out var existing))
                throw new AgentException(AgentErrorCode.Forbidden,
                    $"The level folder already holds {existing}; an import never writes over a file and the " +
                    "editor would silently rename the copy. Rename the source file and import again.");
        }

        public static bool IsKind(string kind) => kind is Texture or Font or Audio;

        /// <summary> The kind in its singular form, so <c>resources_list</c>'s plural names work here too.
        /// </summary>
        public static string Normalize(string kind)
        {
            var lower = kind?.Trim().ToLowerInvariant();
            return lower is "textures" or "fonts" or "audios" ? lower.Substring(0, lower.Length - 1) : lower;
        }

        public static bool IsAccepted(string kind, string extension)
        {
            if (string.IsNullOrEmpty(extension)) return false;

            switch (kind)
            {
                case Texture:
                    return Array.IndexOf(TextureExtensions, extension.ToLowerInvariant()) >= 0;
                case Font:
                    return ResourceUtils.GetFontTypeFromFileExtension(extension) != FontResourceType.Undefined;
                case Audio:
                    return ResourceUtils.IsSupportedAudioExtension(extension);
                default:
                    return false;
            }
        }

        // LevelResourcesService.ResolveUri decides the same way: a file already inside the level folder is
        // referenced where it is and nothing is copied.
        private static bool CopyWouldOverwrite(string path, string levelBase, out string existing)
        {
            existing = null;
            var levelDirectory = Path.GetFullPath(levelBase);
            var source = Path.GetFullPath(path);
            if (source.StartsWith(levelDirectory, StringComparison.OrdinalIgnoreCase)) return false;

            var destination = Path.Combine(levelDirectory, Path.GetFileName(source));
            if (!File.Exists(destination)) return false;

            existing = Path.GetFileName(destination);
            return true;
        }

        private static string Accepted(string kind) => kind switch
        {
            Texture => string.Join(", ", TextureExtensions),
            Audio => string.Join(", ", ResourceUtils.SupportedAudioExtensions),
            _ => ".ttf, .otf, .ttc",
        };
    }
}