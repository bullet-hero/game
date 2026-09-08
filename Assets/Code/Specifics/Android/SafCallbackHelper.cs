using System;
using UnityEngine;

namespace BH.Specifics.Android
{
    // A CALLBACK FROM `AndroidJavaProxy` ARRIVES ON ANDROID'S UI THREAD, not on Unity's, and almost
    // nothing in this project may be touched from there - a `UniTaskCompletionSource` completing off
    // the main thread resumes its whole continuation chain off the main thread, which is where a
    // picker's answer would go on to build a store, open a loading screen and touch UI Toolkit.
    //
    // So one hidden object owns the hop. It is created lazily, on the first pick of the session, and
    // then kept: a picker is used a handful of times per session and a `GameObject` per pick is
    // churn for nothing. `DontDestroyOnLoad`, because a screen swap happens while a picker is open.
    //
    // The queue is a plain `Action` under a lock rather than anything cleverer: at most one picker
    // can be open at a time, since the system dialog is modal over the whole app.

    /// <summary> Moves a JNI callback onto Unity's main thread. </summary>
    internal sealed class SafCallbackHelper : MonoBehaviour
    {
        private static SafCallbackHelper _instance;

        private readonly object _lock = new();
        private Action _pending;

        /// <summary> The session's helper, created on first use. Main thread only. </summary>
        public static SafCallbackHelper Instance
        {
            get
            {
                if (_instance != null) return _instance;

                var host = new GameObject(nameof(SafCallbackHelper)) { hideFlags = HideFlags.HideAndDontSave };
                _instance = host.AddComponent<SafCallbackHelper>();
                DontDestroyOnLoad(host);
                return _instance;
            }
        }

        /// <summary> Runs this on the next main-thread frame. Callable from any thread. </summary>
        public void Post(Action action)
        {
            if (action == null) return;

            lock (_lock) _pending += action;
        }

        private void Update()
        {
            Action queued;
            lock (_lock)
            {
                if (_pending == null) return;
                queued = _pending;
                _pending = null;
            }

            // Never let one callback's exception swallow the next one, and never let it kill the
            // helper: a dead helper means every later picker hangs on an await that cannot complete.
            try
            {
                queued();
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
            }
        }

        /// <summary> Drops the session's helper. `SubsystemRegistration` calls this, since domain
        /// reload is disabled in this project and a static would otherwise point at a destroyed
        /// object on the second Play session. </summary>
        public static void ResetForSession() => _instance = null;
    }
}
