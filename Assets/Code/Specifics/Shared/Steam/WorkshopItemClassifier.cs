using System;
using System.Collections.Generic;
using System.IO;
using BH.SDK.Models;
using BH.SDK.Serialization.Serializers;

namespace BH.Specifics.Shared.Steam
{
    /// <summary> What one Workshop item folder holds. </summary>
    public enum WorkshopItemKind
    {
        /// <summary> Neither marker - a folder nothing here can open. </summary>
        Unknown = 0,

        /// <summary> A level: metadata.* at the root. </summary>
        Level = 1,

        /// <summary> A resource collection: collection.* at the root. </summary>
        Collection = 2,
    }

    // ONE ITEM KIND ON STEAM, TWO ON DISK. A subscribed item's folder is either a level or a collection,
    // and the Workshop does not say which on the disk half of the scan - its folders are named by
    // published file id and nothing else. So the answer is read off the files, by the same marker each
    // reader already locates: metadata.* makes a level (LevelLoaderService), collection.* makes a
    // collection (CollectionReader). A folder holding BOTH is a level: a level folder is the older
    // shape, every build before collections reads it that way, and a stray manifest beside a level
    // must not hide it.
    //
    // PURE, taking names rather than touching a disk, for SteamWorkshopMerge's reason: everything
    // around it is a live Steam client and untestable, so what can be decided without one is decided
    // here.

    /// <summary> Classifies a Workshop item folder by the files at its root. </summary>
    public static class WorkshopItemClassifier
    {
        /// <summary> Which kind the file names at a folder's root make it. Case-insensitive, since the
        /// folder may have come from any file system. </summary>
        public static WorkshopItemKind Classify(IEnumerable<string> rootFileNames)
        {
            if (rootFileNames == null) return WorkshopItemKind.Unknown;

            var collection = false;
            foreach (var name in rootFileNames)
            {
                if (string.IsNullOrEmpty(name)) continue;
                if (IsDocument(name, FileNames.MetadataFileBaseName)) return WorkshopItemKind.Level;
                if (IsDocument(name, FileNames.CollectionFileBaseName)) collection = true;
            }

            return collection ? WorkshopItemKind.Collection : WorkshopItemKind.Unknown;
        }

        /// <summary> Reads the names at a folder's root and classifies it. Unknown when the folder
        /// cannot be read. </summary>
        public static WorkshopItemKind Classify(string folder)
        {
            try
            {
                var names = new List<string>();
                foreach (var file in Directory.EnumerateFiles(folder))
                    names.Add(Path.GetFileName(file));
                return Classify(names);
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                return WorkshopItemKind.Unknown;
            }
        }

        private static bool IsDocument(string name, string baseName)
        {
            foreach (var format in SerializationTypeExtensions.ProbeOrder)
                if (string.Equals(name, baseName + format.ToFileExtension(), StringComparison.OrdinalIgnoreCase))
                    return true;
            return false;
        }
    }
}
