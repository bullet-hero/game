using System;
using UnityEngine;
using UnityEngine.Scripting;

namespace BH.Specifics.Android
{
    // The C# side of BHStorageReceiver. `[Preserve]` on OnPicked is load-bearing (IL2CPP strips it, then
    // NoSuchMethodError). The helper is resolved by the CONSTRUCTOR, never by OnPicked: that runs on
    // Android's UI thread, where creating a GameObject takes the app down.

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
