using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using BH.Core.Models.Levels;
using BH.SDK.Models.SettingGroups;
using BH.Services.Shared.Build;
using BH.Specifics.Shared.Steam;
using BH.Shared.Logging;
using Cysharp.Threading.Tasks;
using Steamworks;
using Steamworks.Ugc;

namespace BH.Specifics.Steam
{
    // Two ways to ask: the QUERY and the DISK; an item is ONE folder named by file id. `ShowAllFoundContent`
    // OFF: the query is the answer; ON: both run, disk-only items marked NotListed. A FAILED query is not an
    // empty one: both modes list the disk, all Unverified. Untestable. Why: BUILD_SPECIFICATIONS.md

    /// <summary> Workshop item folders, as Steam lists them and as they sit on disk. </summary>
    public sealed class SteamWorkshopItems
    {
        /// <summary> One item folder and whether Steam vouches for it. </summary>
        public readonly struct Item
        {
            /// <summary> The item's folder. </summary>
            public readonly string Path;

            /// <summary> Confirmed, not listed, or unverified. </summary>
            public readonly LevelSourceConfidence Confidence;

            /// <summary> Built from its parts. </summary>
            public Item(string path, LevelSourceConfidence confidence)
            {
                Path = path;
                Confidence = confidence;
            }
        }

        // Steam pages these fifty at a time. The cap guards against a paging bug becoming an endless
        // run of requests, not against a player subscribing to a lot - crossing it is reported.
        private const int MaxPages = 20;

        private readonly uint _appId;
        private readonly GeneralSettings _settings;

        /// <summary> The settings are held as a LIVE reference, never copied: the player may turn
        /// `ShowAllFoundContent` on while a browser is open, and the next scan must honour it. </summary>
        public SteamWorkshopItems(uint appId, GeneralSettings settings)
        {
            _appId = appId;
            _settings = settings;
        }

        /// <summary> Appends every item folder, with its confidence. </summary>
        public async UniTask CollectAsync(List<Item> output, CancellationToken token)
        {
            if (!SteamRuntime.EnsureInitialized(_appId)) return; // EnsureInitialized said why, once.

            // Collected apart from `output` so a query that fails half way contributes nothing -
            // otherwise the disk half would append its own copy of whatever already landed.
            var subscribed = new List<string>();
            var queried = await TryCollectSubscribed(subscribed, token);

            // Steam could not be asked. Both modes agree here, and both mark everything: what is on
            // disk is all there is to show, and none of it is confirmed or missing - only unchecked.
            if (!queried)
            {
                Append(output, CollectFromDisk(token), LevelSourceConfidence.Unverified);
                return;
            }

            if (!_settings.ShowAllFoundContent)
            {
                Append(output, subscribed, LevelSourceConfidence.Confirmed);
                return;
            }

            foreach (var folder in SteamWorkshopMerge.Combine(subscribed, CollectFromDisk(token)))
            {
                if (token.IsCancellationRequested) return;

                var confidence = folder.Unconfirmed
                    ? LevelSourceConfidence.NotListed
                    : LevelSourceConfidence.Confirmed;
                output.Add(new Item(folder.Path, confidence));
            }
        }

        private static void Append(List<Item> output, List<string> folders, LevelSourceConfidence confidence)
        {
            foreach (var folder in folders)
                output.Add(new Item(folder, confidence));
        }

        /// <summary> Appends the folder of every installed subscribed item, or reports that Steam
        /// could not be asked. False is the only thing that may fall back. </summary>
        private async UniTask<bool> TryCollectSubscribed(List<string> output, CancellationToken token)
        {
            try
            {
                var collected = 0;
                for (var page = 1; page <= MaxPages; page++)
                {
                    var query = Query.All.WhereUserSubscribed(SteamClient.SteamId);
                    var result = await SteamRuntime.AwaitPumped(query.GetPageAsync(page), token);

                    // Null is Steam refusing the request - offline, logged out, rate limited. An
                    // empty page is a real answer and ends the walk without falling back.
                    if (result == null) return ReportRefused(page);

                    var value = result.Value;
                    if (value.ResultCount == 0) return true;

                    foreach (var item in value.Entries)
                    {
                        if (token.IsCancellationRequested) return true;

                        collected++;
                        if (!item.IsInstalled) continue; // Still downloading, or removed by Steam.

                        var directory = item.Directory;
                        if (!string.IsNullOrEmpty(directory)) output.Add(directory);
                    }

                    if (collected >= value.TotalCount) return true;
                }

                BHLogger.LogWarning<SteamWorkshopItems>(
                    $"Stopped after {MaxPages} pages of subscribed workshop items - anything beyond " +
                    "that is not listed. This is a paging guard, not a subscription limit.");
                return true;
            }
            catch (OperationCanceledException)
            {
                return true; // The browser closed mid-scan. Not a failure, and nothing falls back.
            }
            catch (Exception exception)
            {
                BHLogger.LogWarning<SteamWorkshopItems>(
                    $"Steam workshop query failed ({exception.Message}) - reading the content " +
                    "folder from disk instead.");
                return false;
            }
        }

        private static bool ReportRefused(int page)
        {
            BHLogger.LogWarning<SteamWorkshopItems>(
                $"Steam returned no result for page {page} of the subscribed workshop items - the " +
                "client is offline or logged out. Reading the content folder from disk instead.");
            return false;
        }

        /// <summary> Every folder sitting in this app's workshop content directory, whatever Steam
        /// thinks of them. Empty when the directory cannot be located at all. </summary>
        private List<string> CollectFromDisk(CancellationToken token)
        {
            var found = new List<string>();

            var root = LocateContentFolder();
            if (root == null) return found;

            var directory = new DirectoryInfo(root);
            if (!directory.Exists) return found; // Nothing subscribed, or nothing downloaded yet.

            foreach (var item in directory.EnumerateDirectories())
            {
                if (token.IsCancellationRequested) return found;
                found.Add(item.FullName);
            }

            return found;
        }

        // In order of how much they guess: the client's `AppInstallDir` first, then SteamInstallLocations
        // (see there for why this route ships).
        private string LocateContentFolder()
        {
            var fromInstall = SteamWorkshopPath.Resolve(SteamApps.AppInstallDir(_appId), _appId);
            if (fromInstall != null && Directory.Exists(fromInstall)) return fromInstall;

            foreach (var steamRoot in SteamInstallLocations.Candidates(BuildSpecifications.GetPlatform()))
            {
                if (!Directory.Exists(steamRoot)) continue;

                // The client's own root is a library whether or not the file lists it.
                var found = FirstExisting(steamRoot);
                if (found != null) return found;

                foreach (var library in ReadLibraries(steamRoot))
                {
                    found = FirstExisting(library);
                    if (found != null) return found;
                }
            }

            return fromInstall; // Null unless it existed but was empty - reported by the caller.
        }

        private string FirstExisting(string libraryRoot)
        {
            var path = SteamWorkshopPath.InLibrary(libraryRoot, _appId);
            return path != null && Directory.Exists(path) ? path : null;
        }

        private static List<string> ReadLibraries(string steamRoot)
        {
            try
            {
                var file = SteamLibraryFolders.FileIn(steamRoot);
                return File.Exists(file)
                    ? SteamLibraryFolders.Parse(File.ReadAllText(file))
                    : new List<string>();
            }
            catch (Exception exception) when (exception is IOException
                                              || exception is UnauthorizedAccessException)
            {
                // A library file this process may not read is not a reason to list no levels at all.
                return new List<string>();
            }
        }
    }
}
