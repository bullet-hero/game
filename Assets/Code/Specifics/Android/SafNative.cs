using System;
using System.Collections.Generic;
using BH.Shared.Logging;
using BH.Specifics.Shared.Storage;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace BH.Specifics.Android
{
    // `ISafNative` OVER JNI, and the only file in this project that talks to a JVM. Everything it
    // does is a call into `BHStorage.java`; all of the reasoning about what those calls MEAN lives
    // in `SafContentStore`, one assembly down, where it is testable.
    //
    // THREE THINGS ABOUT IT ARE NOT OPTIONAL.
    //
    // 1. THE THREAD MUST BE ATTACHED. `LevelPackageService` runs its whole pipeline through
    //    `UniTask.RunOnThreadPool`, so every method below the pickers is called from a pool thread
    //    that the JVM has never heard of. `AndroidJNI.AttachCurrentThread` is what makes a call from
    //    there legal; without it the process dies rather than throwing. It is idempotent, and the
    //    `[ThreadStatic]` flag only keeps the common path from paying for it.
    //
    // 2. NOTHING IS DETACHED. A pool thread outlives any one export and will be handed the next
    //    call too; detaching per call would re-attach per call, and detaching a thread the runtime
    //    still owns is how a JVM crashes on shutdown. Attached-for-the-session is what every plugin
    //    in this ecosystem does.
    //
    // 3. `IsAvailable` IS ALSO AN EDITOR CHECK. This assembly compiles whenever the Android build
    //    target is active - including in the Editor, which is the whole reason it is gated on
    //    `UNITY_ANDROID` rather than on `includePlatforms` - and there is no JVM in the Editor. One
    //    property answers "am I on a device" so no caller ever has to.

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

        // A CANCELLED PICKER RESOLVES TO NULL RATHER THAN THROWING, and every failure below does
        // the same. `FileSystemService` has always answered null for "the author backed out", so
        // "no system picker could be opened" arriving the same way keeps every caller's existing
        // null branch correct instead of needing a try/catch each.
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

                // `UnityPlayer.currentActivity` rather than Unity 6's own `AndroidApplication
                // .currentActivity`: this file is compiled only under an Android target, so it is
                // the one file in the project that cannot be checked by an ordinary desktop compile,
                // and the older accessor is the one every Android plugin in this ecosystem uses and
                // that Unity keeps working across versions.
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
