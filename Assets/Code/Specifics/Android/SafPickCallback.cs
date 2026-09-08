using System;
using UnityEngine;
using UnityEngine.Scripting;

namespace BH.Specifics.Android
{
    // THE C# SIDE OF `BHStorageReceiver`. An `AndroidJavaProxy` is the only way a Java interface can
    // be implemented in managed code, and it is how a picker's answer comes back at all - there is
    // no polling API for an Activity result.
    //
    // `[Preserve]` ON THE CALLBACK IS LOAD-BEARING. Nothing in managed code calls `OnPicked`, so
    // IL2CPP's stripper removes it and the proxy answers a `NoSuchMethodError` at the exact moment
    // the player has finished choosing a folder - which reads as the picker doing nothing.
    //
    // THE HELPER IS RESOLVED BY THE CONSTRUCTOR, NEVER BY `OnPicked`, and that is not a style
    // choice: `OnPicked` runs on Android's UI thread, and `SafCallbackHelper.Instance` creates a
    // `GameObject` on first use - which is illegal off Unity's main thread and takes the whole app
    // down. The constructor runs on the main thread, just before the picker is started, so by the
    // time Java can call back the helper already exists.

    /// <summary> Receives one picker's answer from Java. </summary>
    [Preserve]
    internal sealed class SafPickCallback : AndroidJavaProxy
    {
        private readonly Action<string> _onPicked;
        private readonly SafCallbackHelper _helper;

        /// <summary> Main thread only - it resolves the callback helper. </summary>
        public SafPickCallback(Action<string> onPicked)
            : base("com.vertoker.bullethero.BHStorageReceiver")
        {
            _onPicked = onPicked;
            _helper = SafCallbackHelper.Instance;
        }

        [Preserve]
        // ReSharper disable once InconsistentNaming - the name is Java's, not this project's.
        public void OnPicked(string uri)
        {
            // Java answers an EMPTY STRING for "the player backed out", never null, because a null
            // crossing JNI is ambiguous with a failed call. Normalizing here is what lets everything
            // above treat null as the one cancellation shape.
            var result = string.IsNullOrEmpty(uri) ? null : uri;
            _helper.Post(() => _onPicked(result));
        }
    }
}
