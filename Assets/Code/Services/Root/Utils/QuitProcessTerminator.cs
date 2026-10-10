#if BH_BUILD_WIN && !UNITY_EDITOR
using System;
using System.Runtime.InteropServices;
using BH.Shared.Logging;
using UnityEngine;

namespace BH.Services.Root.Utils
{
    // OFF. A workaround for a Unity 6 / Windows 11 Input System bug (process outlives its window); the reason
    // it is off, the delete condition and the re-enable rules are in Docs/Architecture/APP_QUIT.md.
    // `!UNITY_EDITOR` is not optional: BH_BUILD_WIN is defined in the Editor too.

    /// <summary> Ends the process once Unity has quit, working around a Unity 6 bug that leaves the
    /// player running in the background on Windows. Windows builds only. </summary>
    public sealed class QuitProcessTerminator : MonoBehaviour
    {
        // OFF until a hang is actually measured; on, it made every exit abnormal
        // (Docs/Architecture/APP_QUIT.md).

        /// <summary> The rubber for the whole thing. False leaves the process to exit on its own,
        /// which is what a fixed engine would do - and what this engine, measured, already does. </summary>
        public const bool Enabled = false;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install()
        {
            if (!Enabled) return;

            // HideAndDontSave carries "survives a scene load" with it, so no DontDestroyOnLoad is
            // needed and nothing lists this object anywhere a player or an author could see it.
            var host = new GameObject(nameof(QuitProcessTerminator)) { hideFlags = HideFlags.HideAndDontSave };
            host.AddComponent<QuitProcessTerminator>();
        }

        private void OnApplicationQuit()
        {
            // Logged before the call and never after, for the obvious reason. A player log that ends
            // on this line ended because of this line - which is what tells the next reader that the
            // workaround fired rather than that something crashed here.
            BHLogger.Log<QuitProcessTerminator>(
                "Quit finished - terminating the process (Unity background-process workaround).");

            TerminateProcess(GetCurrentProcess(), 0);
        }

        [DllImport("kernel32.dll")]
        private static extern IntPtr GetCurrentProcess();

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool TerminateProcess(IntPtr process, uint exitCode);
    }
}
#endif
