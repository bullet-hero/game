using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using BH.SDK.Services.Content;

namespace BH.Specifics.Shared.Storage
{
    // THE THIRD `IContentStore`, after the SDK's own directory and memory ones - and the reason that
    // interface was written the way it was. Its header names the server's `DbContentStore` as "one
    // more class with nothing else to change"; this is that claim being cashed in on a phone. Every
    // pipeline above it - `LevelArchiveBuilder`, `LevelArchiveWriter`, `LevelArchiveReader`,
    // `TarGzService` - reaches Android without a line of Android in it.
    //
    // IT LIVES OUTSIDE THE SDK because it needs `Application.temporaryCachePath` and, one layer down
    // through `ISafNative`, a JVM. The SDK stays `noEngineReferences` and stays shippable as a
    // server DLL, which is the whole point of the split.
    //
    // ROOTED BY CONSTRUCTION, exactly like `DirectoryContentStore`. It holds one TREE uri and is
    // addressed only by relative paths, each of which goes through `ContentPath.Require`. There is
    // nothing to escape to: a document uri is resolved by walking the tree from the root one segment
    // at a time, so a name cannot name a sibling of the root however it is spelled. That makes the
    // containment guarantee structural here rather than a string comparison, which is strictly
    // stronger than what the directory store can do.
    //
    // BYTES GO THROUGH A TEMPORARY FILE IN BOTH DIRECTIONS, and it buys three things at once: JNI is
    // crossed once per file instead of once per read; the stream handed back is a real `FileStream`,
    // which is SEEKABLE, and `LevelArchiveReader.ReadAsync(Stream)` requires exactly that and cannot
    // get it from a content provider; and `OpenWriteAsync`'s contract - "the blob is only complete
    // once the returned stream is disposed" - becomes literally true, since the commit IS the
    // dispose. `MemoryContentStore.CommittingStream` makes the same call for the same reason.
    //
    // RESOLUTION IS CACHED, and it has to be: every uri lookup is an IPC round trip to a document
    // provider, and an archive of two hundred files would otherwise re-walk its folder chain two
    // hundred times. The cache is per-store and per-session; a store is built for one export or one
    // import and thrown away, so nothing here has to notice the folder changing underneath it.

    /// <summary> An <see cref="IContentStore"/> over a folder the player granted through Android's
    /// Storage Access Framework. </summary>
    public sealed class SafContentStore : IContentStore
    {
        private readonly ISafNative _native;
        private readonly string _treeUri;
        private readonly string _tempRoot;

        // Relative store path -> document uri. The empty string is the root itself, seeded in the
        // constructor so the walk below has somewhere to start.
        private readonly Dictionary<string, string> _uris = new(StringComparer.Ordinal);

        public SafContentStore(ISafNative native, string treeUri, string tempRoot, string name = null)
        {
            _native = native ?? throw new ArgumentNullException(nameof(native));
            if (string.IsNullOrEmpty(treeUri)) throw new ArgumentNullException(nameof(treeUri));
            if (string.IsNullOrEmpty(tempRoot)) throw new ArgumentNullException(nameof(tempRoot));

            _treeUri = treeUri;
            _tempRoot = tempRoot;
            _uris[string.Empty] = treeUri;

            Name = string.IsNullOrEmpty(name) ? (_native.DisplayName(treeUri) ?? "folder") : name;
        }

        public string Name { get; }

        /// <summary> The tree uri this store is rooted at, for a host that has to name it. The
        /// counterpart of <c>DirectoryContentStore.Root</c>, and deliberately a string: there is no
        /// <see cref="DirectoryInfo"/> behind any of this. </summary>
        public string TreeUri => _treeUri;

        public ValueTask<bool> ExistsAsync(string path, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            ContentPath.Require(path, nameof(path));

            var uri = ResolveFile(path, create: false);
            return new ValueTask<bool>(uri != null);
        }

        public ValueTask<IReadOnlyList<string>> ListAsync(string prefix, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();

            var results = new List<string>();
            Walk(_treeUri, string.Empty, prefix, results, token);

            // Ordinal, so two listings of the same content agree and a pack of it is reproducible -
            // the SDK's own requirement, restated here because a provider's own order is arbitrary.
            results.Sort(StringComparer.Ordinal);
            return new ValueTask<IReadOnlyList<string>>(results);
        }

        public ValueTask<Stream> OpenReadAsync(string path, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            ContentPath.Require(path, nameof(path));

            var uri = ResolveFile(path, create: false);
            if (uri == null)
                throw new FileNotFoundException($"No '{path}' in store '{Name}'.", path);

            var staged = NewTempPath();
            _native.ReadToFile(uri, staged);

            Stream stream = new TemporaryReadStream(staged);
            return new ValueTask<Stream>(stream);
        }

        public ValueTask<Stream> OpenWriteAsync(string path, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            ContentPath.Require(path, nameof(path));

            // The document is created NOW rather than on commit, for the reason the directory store
            // creates its folders now: a write that cannot land should fail where the caller asked
            // for the stream, not one `Dispose` later inside a `using` nobody is watching.
            var uri = ResolveFile(path, create: true);
            if (uri == null)
                throw new IOException($"Could not create '{path}' in store '{Name}'.");

            var staged = NewTempPath();
            Stream stream = new CommittingStream(staged, _native, uri);
            return new ValueTask<Stream>(stream);
        }

        public ValueTask DeleteAsync(string path, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            ContentPath.Require(path, nameof(path));

            var uri = ResolveFile(path, create: false);
            if (uri == null) return default; // Removing a blob that is not there is not an error.

            _native.Delete(uri);
            _uris.Remove(path);
            return default;
        }

        public ValueTask<long> GetLengthAsync(string path, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            ContentPath.Require(path, nameof(path));

            var uri = ResolveFile(path, create: false);
            if (uri == null)
                throw new FileNotFoundException($"No '{path}' in store '{Name}'.", path);

            var length = _native.Length(uri);
            if (length < 0)
                throw new FileNotFoundException($"No '{path}' in store '{Name}'.", path);

            return new ValueTask<long>(length);
        }

        #region Resolution

        // A store path is `a/b/c.png`; a document uri is opaque and reachable only by asking each
        // folder for its child. So the walk is per SEGMENT, and every segment it resolves is cached
        // under its own prefix - which is what makes writing a hundred files into one subfolder cost
        // one folder lookup rather than a hundred.
        //
        // `create` is what separates a read from a write, and it applies to the FOLDERS as well as
        // to the file: `DirectoryContentStore.OpenWriteAsync` creates the directories it needs, and
        // a store that did not would refuse every nested resource an export writes.

        private string ResolveFile(string path, bool create)
        {
            if (_uris.TryGetValue(path, out var cached)) return cached;

            var separator = path.LastIndexOf(ContentPath.Separator);
            var folderPath = separator < 0 ? string.Empty : path.Substring(0, separator);
            var fileName = separator < 0 ? path : path.Substring(separator + 1);

            var folderUri = ResolveFolder(folderPath, create);
            if (folderUri == null) return null;

            var uri = _native.ChildUri(folderUri, fileName);
            if (uri == null && create)
                uri = _native.CreateFile(folderUri, fileName, SafMimeTypes.ForFileName(fileName));

            if (uri != null) _uris[path] = uri;
            return uri;
        }

        private string ResolveFolder(string folderPath, bool create)
        {
            if (_uris.TryGetValue(folderPath, out var cached)) return cached;

            var separator = folderPath.LastIndexOf(ContentPath.Separator);
            var parentPath = separator < 0 ? string.Empty : folderPath.Substring(0, separator);
            var folderName = separator < 0 ? folderPath : folderPath.Substring(separator + 1);

            var parentUri = ResolveFolder(parentPath, create);
            if (parentUri == null) return null;

            var uri = _native.ChildUri(parentUri, folderName);
            if (uri == null && create) uri = _native.CreateDirectory(parentUri, folderName);

            if (uri != null) _uris[folderPath] = uri;
            return uri;
        }

        private void Walk(string folderUri, string folderPath, string prefix,
            List<string> results, CancellationToken token)
        {
            foreach (var entry in _native.ListChildren(folderUri))
            {
                token.ThrowIfCancellationRequested();

                var childPath = folderPath.Length == 0
                    ? entry.Name
                    : folderPath + ContentPath.Separator + entry.Name;

                if (entry.IsDirectory)
                {
                    _uris[childPath] = entry.Uri;
                    Walk(entry.Uri, childPath, prefix, results, token);
                    continue;
                }

                // A blob the store cannot ADDRESS is not listed - `DirectoryContentStore`'s own rule,
                // and it bites harder here: a document provider will happily report a display name
                // carrying a slash or a control character, which no store path may contain.
                if (!ContentPath.IsValid(childPath)) continue;
                if (!ContentPath.HasPrefix(childPath, prefix)) continue;

                _uris[childPath] = entry.Uri;
                results.Add(childPath);
            }
        }

        private string NewTempPath()
        {
            System.IO.Directory.CreateDirectory(_tempRoot);
            return Path.Combine(_tempRoot, "saf_" + Guid.NewGuid().ToString("N"));
        }

        #endregion

        #region Streams

        /// <summary> A staged copy of a document, deleted when the reader is done with it. </summary>
        private sealed class TemporaryReadStream : FileStream
        {
            private readonly string _path;
            private bool _cleaned;

            public TemporaryReadStream(string path)
                : base(path, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, useAsync: true)
                => _path = path;

            protected override void Dispose(bool disposing)
            {
                base.Dispose(disposing);
                if (_cleaned) return;
                _cleaned = true;

                try
                {
                    if (File.Exists(_path)) File.Delete(_path);
                }
                catch (IOException)
                {
                    // A staged copy nobody can delete is litter in a cache directory the OS clears,
                    // not a failed write. Never let it surface as one.
                }
            }
        }

        // COMMIT EXACTLY ONCE, and the flag is what guarantees it: `Dispose` runs again from the
        // finalizer path and from a caller that disposes twice, and a second `WriteFromFile` would
        // push the bytes across JNI a second time. `MemoryContentStore.CommittingStream` carries the
        // same `_committed` guard for the same reason.

        /// <summary> A staged file that becomes the document's contents when it is disposed. </summary>
        private sealed class CommittingStream : FileStream
        {
            private readonly string _path;
            private readonly ISafNative _native;
            private readonly string _uri;
            private bool _committed;

            public CommittingStream(string path, ISafNative native, string uri)
                : base(path, FileMode.Create, FileAccess.Write, FileShare.None, 4096, useAsync: true)
            {
                _path = path;
                _native = native;
                _uri = uri;
            }

            protected override void Dispose(bool disposing)
            {
                base.Dispose(disposing);
                if (_committed) return;
                _committed = true;

                try
                {
                    _native.WriteFromFile(_uri, _path);
                }
                finally
                {
                    try
                    {
                        if (File.Exists(_path)) File.Delete(_path);
                    }
                    catch (IOException)
                    {
                        // See TemporaryReadStream.
                    }
                }
            }
        }

        #endregion
    }
}
