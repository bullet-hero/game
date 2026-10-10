using System;
using System.Collections.Generic;
using BH.Shared.Logging;
using BH.Specifics.Shared.Storage;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace BH.Specifics.Android
{
    // ISafNative over JNI; meaning lives in SafContentStore. 1) The thread MUST be attached (pool threads,
    // else the process dies); 2) NOTHING is detached; 3) `IsAvailable` is also an Editor check (compiles
    // under the Android target, no JVM). Why: ANDROID_STORAGE.md

    /// <summary> Android's Storage Access Framework, over JNI. </summary>
    internal sealed class SafNative : ISafNative
    {
        private const string StorageClass = "com.vertoker.bullethero.BHStorage";
        private const char RecordSeparator = '\u001E';
        private const char FieldSeparator = '\u001F';

        [ThreadStatic] private static bool _threadAttached;

        private AndroidJavaClass _storage;
        private AndroidJavaObject _activity;

        public bool IsAvailable => Application.platform == RuntimePlatform.Android;

        #region Pickers

        public UniTask<string> PickTreeAsync(string initialTreeUri)
            => PickAsync(callback => Storage.CallStatic(
                "PickTree", Activity, initialTreeUri ?? string.Empty, callback));

        public UniTask<string> PickDocumentAsync(string[] mimeTypes)
            => PickAsync(callback => Storage.CallStatic(
                "PickDocument", Activity, mimeTypes ?? new[] { "*/*" }, callback));

        public UniTask<string> CreateDocumentAsync(string defaultName, string mimeType)
            => PickAsync(callback => Storage.CallStatic(
                "CreateDocument", Activity, defaultName ?? string.Empty,
                mimeType ?? SafMimeTypes.Fallback, callback));

        // A cancelled picker AND every failure resolve to null, so FileSystemService callers keep their one
        // existing null branch.
        private UniTask<string> PickAsync(Action<AndroidJavaProxy> start)
        {
            if (!IsAvailable) return UniTask.FromResult<string>(null);

            var completion = new UniTaskCompletionSource<string>();

            // Built on the MAIN thread, before anything is started: the proxy resolves the callback
            // helper in its constructor, and that creates a GameObject.
            var callback = new SafPickCallback(uri => completion.TrySetResult(uri));

            try
            {
                start(callback);
            }
            catch (Exception exception)
            {
                BHLogger.LogError<SafNative>($"Could not open the system picker: {exception.Message}");
                return UniTask.FromResult<string>(null);
            }

            return completion.Task;
        }

        #endregion

        #region Grants

        public IReadOnlyList<SafGrant> ListPersisted()
        {
            var grants = new List<SafGrant>();
            if (!IsAvailable) return grants;

            var raw = CallString("ListPersisted", Activity);
            foreach (var record in Records(raw))
            {
                var fields = record.Split(FieldSeparator);
                if (fields.Length < 2) continue;

                grants.Add(new SafGrant(fields[0], fields[1]));
            }

            return grants;
        }

        public void ReleasePersisted(string treeUri)
        {
            if (!IsAvailable || string.IsNullOrEmpty(treeUri)) return;
            Call("ReleasePersisted", Activity, treeUri);
        }

        #endregion

        #region Tree

        public string DisplayName(string uri)
        {
            if (!IsAvailable || string.IsNullOrEmpty(uri)) return null;
            return Empty(CallString("DisplayName", Activity, uri));
        }

        public string ChildUri(string parentUri, string name)
        {
            if (!IsAvailable || string.IsNullOrEmpty(parentUri)) return null;
            return Empty(CallString("ChildUri", Activity, parentUri, name));
        }

        public IReadOnlyList<SafEntry> ListChildren(string parentUri)
        {
            var entries = new List<SafEntry>();
            if (!IsAvailable || string.IsNullOrEmpty(parentUri)) return entries;

            var raw = CallString("ListChildren", Activity, parentUri);
            foreach (var record in Records(raw))
            {
                var fields = record.Split(FieldSeparator);
                if (fields.Length < 3) continue;

                entries.Add(new SafEntry(fields[0], fields[1], fields[2] == "1"));
            }

            return entries;
        }

        public bool IsDirectory(string uri)
        {
            if (!IsAvailable || string.IsNullOrEmpty(uri)) return false;
            return CallBool("IsDirectory", Activity, uri);
        }

        public bool Exists(string uri)
        {
            if (!IsAvailable || string.IsNullOrEmpty(uri)) return false;
            return CallBool("Exists", Activity, uri);
        }

        public long Length(string uri)
        {
            if (!IsAvailable || string.IsNullOrEmpty(uri)) return -1;
            return CallLong("Length", Activity, uri);
        }

        public string CreateFile(string parentUri, string name, string mimeType)
        {
            if (!IsAvailable || string.IsNullOrEmpty(parentUri)) return null;
            return Empty(CallString("CreateFile", Activity, parentUri, name,
                mimeType ?? SafMimeTypes.Fallback));
        }

        public string CreateDirectory(string parentUri, string name)
        {
            if (!IsAvailable || string.IsNullOrEmpty(parentUri)) return null;
            return Empty(CallString("CreateDirectory", Activity, parentUri, name));
        }

        public void Delete(string uri)
        {
            if (!IsAvailable || string.IsNullOrEmpty(uri)) return;
            Call("Delete", Activity, uri);
        }

        public void ReadToFile(string uri, string destinationPath)
        {
            if (!IsAvailable) return;
            if (!CallBool("ReadToFile", Activity, uri, destinationPath))
                throw new System.IO.IOException($"Could not read '{uri}'.");
        }

        public void WriteFromFile(string uri, string sourcePath)
        {
            if (!IsAvailable) return;
            if (!CallBool("WriteFromFile", Activity, uri, sourcePath))
                throw new System.IO.IOException($"Could not write '{uri}'.");
        }

        #endregion

        #region JNI plumbing

        private AndroidJavaClass Storage
        {
            get
            {
                Attach();
                return _storage ??= new AndroidJavaClass(StorageClass);
            }
        }

        private AndroidJavaObject Activity
        {
            get
            {
                Attach();
                if (_activity != null) return _activity;

                // `UnityPlayer.currentActivity`, not Unity 6's AndroidApplication.currentActivity: this file
                // cannot be desktop-compiled, so use the long-stable accessor.
                using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                _activity = player.GetStatic<AndroidJavaObject>("currentActivity");
                return _activity;
            }
        }

        private static void Attach()
        {
            if (_threadAttached) return;
            AndroidJNI.AttachCurrentThread();
            _threadAttached = true;
        }

        private void Call(string method, params object[] arguments)
        {
            try
            {
                Storage.CallStatic(method, arguments);
            }
            catch (Exception exception)
            {
                BHLogger.LogWarning<SafNative>($"{method} failed: {exception.Message}");
            }
        }

        private string CallString(string method, params object[] arguments)
        {
            try
            {
                return Storage.CallStatic<string>(method, arguments);
            }
            catch (Exception exception)
            {
                BHLogger.LogWarning<SafNative>($"{method} failed: {exception.Message}");
                return null;
            }
        }

        private bool CallBool(string method, params object[] arguments)
        {
            try
            {
                return Storage.CallStatic<bool>(method, arguments);
            }
            catch (Exception exception)
            {
                BHLogger.LogWarning<SafNative>($"{method} failed: {exception.Message}");
                return false;
            }
        }

        private long CallLong(string method, params object[] arguments)
        {
            try
            {
                return Storage.CallStatic<long>(method, arguments);
            }
            catch (Exception exception)
            {
                BHLogger.LogWarning<SafNative>($"{method} failed: {exception.Message}");
                return -1;
            }
        }

        private static string Empty(string value) => string.IsNullOrEmpty(value) ? null : value;

        private static IEnumerable<string> Records(string raw)
        {
            if (string.IsNullOrEmpty(raw)) yield break;

            foreach (var record in raw.Split(RecordSeparator))
                if (record.Length > 0)
                    yield return record;
        }

        #endregion
    }
}
