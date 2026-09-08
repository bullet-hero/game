using System;
using System.Collections.Generic;
using System.IO;
using BH.Specifics.Shared.Storage;
using Cysharp.Threading.Tasks;

namespace BH.Specifics.Shared.Tests
{
    // WHY `ISafNative` EXISTS AT ALL, in one file. Everything `SafContentStore` decides - how a
    // relative path becomes a document uri, which names may be listed, when a folder is created,
    // when a write commits - is decided against THIS, with no device, no JVM and no Android build
    // target. It is the same call `Services.Shared` makes for the Steam workshop: push everything
    // answerable without the native client down to where a test can reach it.
    //
    // It models a document provider closely enough to catch the mistakes that matter: children are
    // addressed by NAME within a folder rather than by path, a uri is opaque, and a name may be
    // something no store path can hold (this fake will happily serve one, because a real provider
    // will).

    /// <summary> An in-memory Storage Access Framework, for the store's tests. </summary>
    internal sealed class FakeSafNative : ISafNative
    {
        private sealed class Node
        {
            public string Name;
            public bool IsDirectory;
            public byte[] Bytes = Array.Empty<byte>();
            public readonly Dictionary<string, string> Children = new(StringComparer.Ordinal);
        }

        private readonly Dictionary<string, Node> _nodes = new(StringComparer.Ordinal);
        private int _next;

        /// <summary> The root every test starts from. </summary>
        public readonly string RootUri;

        /// <summary> How many times a document's bytes were written. The commit-exactly-once test
        /// is the whole reason this is counted. </summary>
        public int WriteCount { get; private set; }

        public FakeSafNative()
        {
            RootUri = NewUri();
            _nodes[RootUri] = new Node { Name = "root", IsDirectory = true };
        }

        public bool IsAvailable => true;

        #region Authoring a tree for a test

        /// <summary> Puts a blob at a slash-separated path, creating folders on the way. </summary>
        public void Seed(string path, byte[] bytes)
        {
            var segments = path.Split('/');
            var folder = RootUri;
            for (var i = 0; i < segments.Length - 1; i++)
                folder = ChildUri(folder, segments[i]) ?? CreateDirectory(folder, segments[i]);

            var name = segments[segments.Length - 1];
            var uri = ChildUri(folder, name) ?? CreateFile(folder, name, "application/octet-stream");
            _nodes[uri].Bytes = bytes;
        }

        /// <summary> Puts a blob at a path, as UTF-8 text. </summary>
        public void Seed(string path, string text)
            => Seed(path, System.Text.Encoding.UTF8.GetBytes(text));

        /// <summary> Adds a child whose NAME no store path can hold, which a real document provider
        /// is perfectly free to do. </summary>
        public void SeedRawName(string parentUri, string name, string text)
        {
            var uri = CreateFile(parentUri, name, "application/octet-stream");
            _nodes[uri].Bytes = System.Text.Encoding.UTF8.GetBytes(text);
        }

        /// <summary> The bytes at a path, or null. </summary>
        public byte[] BytesAt(string path)
        {
            var segments = path.Split('/');
            var uri = RootUri;
            foreach (var segment in segments)
            {
                uri = ChildUri(uri, segment);
                if (uri == null) return null;
            }

            return _nodes[uri].Bytes;
        }

        #endregion

        #region ISafNative

        public UniTask<string> PickTreeAsync(string initialTreeUri) => UniTask.FromResult(RootUri);
        public UniTask<string> PickDocumentAsync(string[] mimeTypes) => UniTask.FromResult<string>(null);
        public UniTask<string> CreateDocumentAsync(string defaultName, string mimeType)
            => UniTask.FromResult<string>(null);

        public IReadOnlyList<SafGrant> ListPersisted() => new[] { new SafGrant("root", RootUri) };
        public void ReleasePersisted(string treeUri) { }

        public string DisplayName(string uri) => _nodes.TryGetValue(uri, out var node) ? node.Name : null;

        public string ChildUri(string parentUri, string name)
        {
            if (parentUri == null || !_nodes.TryGetValue(parentUri, out var parent)) return null;
            return parent.Children.TryGetValue(name, out var uri) ? uri : null;
        }

        public IReadOnlyList<SafEntry> ListChildren(string parentUri)
        {
            var entries = new List<SafEntry>();
            if (parentUri == null || !_nodes.TryGetValue(parentUri, out var parent)) return entries;

            foreach (var pair in parent.Children)
                entries.Add(new SafEntry(pair.Key, pair.Value, _nodes[pair.Value].IsDirectory));

            return entries;
        }

        public bool IsDirectory(string uri)
            => uri != null && _nodes.TryGetValue(uri, out var node) && node.IsDirectory;

        public bool Exists(string uri) => uri != null && _nodes.ContainsKey(uri);

        public long Length(string uri)
            => uri != null && _nodes.TryGetValue(uri, out var node) && !node.IsDirectory
                ? node.Bytes.Length
                : -1;

        public string CreateFile(string parentUri, string name, string mimeType)
            => Create(parentUri, name, isDirectory: false);

        public string CreateDirectory(string parentUri, string name)
            => Create(parentUri, name, isDirectory: true);

        public void Delete(string uri)
        {
            if (uri == null || !_nodes.ContainsKey(uri)) return;

            foreach (var node in _nodes.Values) node.Children.Remove(NameOf(uri));
            _nodes.Remove(uri);
        }

        public void ReadToFile(string uri, string destinationPath)
        {
            if (uri == null || !_nodes.TryGetValue(uri, out var node))
                throw new IOException("no such document");

            Directory.CreateDirectory(Path.GetDirectoryName(destinationPath) ?? ".");
            File.WriteAllBytes(destinationPath, node.Bytes);
        }

        public void WriteFromFile(string uri, string sourcePath)
        {
            if (uri == null || !_nodes.TryGetValue(uri, out var node))
                throw new IOException("no such document");

            node.Bytes = File.ReadAllBytes(sourcePath);
            WriteCount++;
        }

        #endregion

        private string Create(string parentUri, string name, bool isDirectory)
        {
            if (parentUri == null || !_nodes.TryGetValue(parentUri, out var parent)) return null;
            if (parent.Children.TryGetValue(name, out var existing)) return existing;

            var uri = NewUri();
            _nodes[uri] = new Node { Name = name, IsDirectory = isDirectory };
            parent.Children[name] = uri;
            return uri;
        }

        private string NameOf(string uri) => _nodes.TryGetValue(uri, out var node) ? node.Name : null;

        private string NewUri() => "content://fake/tree/doc" + _next++;
    }
}
