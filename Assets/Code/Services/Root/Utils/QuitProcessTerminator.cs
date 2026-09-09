#if BH_BUILD_WIN && !UNITY_EDITOR
using System;
using System.Runtime.InteropServices;
using BH.Shared.Logging;
using UnityEngine;

namespace BH.Services.Root.Utils
{
    // A WORKAROUND, AND IT IS WRITTEN AS ONE. It kills this process the moment Unity has finished
    // quitting, because Unity 6 on Windows 11 has a live bug where a player built against the Input
    // System package stays alive as a background process after its window closes - Unity's own
    // tracker has it reproducing on 6000.0.31-34 and again from 6000.2.14 onward, blaming the
    // unloading of Windows.Gaming.Input.dll inside RoUninitialize, and this project runs 6000.6 with
    // that package. Nothing here fixes anything: it removes a symptom that belongs to the engine.
    //
    // THE CONDITION FOR DELETING IT is a Unity version where a normal quit leaves no `Bullet
    // Hero.exe` in the task list. Check it on every engine upgrade; `Enabled` is the one edit.
    //
    // IT DOES NOT RUN AFTER EVERY WRITE, WHICH IS WHY IT IS OFF. This was placed in
    // OnApplicationQuit on the belief - stated in Services/Root/CLAUDE.md, and wrong - that
    // `Application.quitting` fires FIRST, before any OnApplicationQuit. A build measured the real
    // order and it is the reverse:
    //
    //     20:55:40.122  OnApplicationQuit - calling Shutdown
    //     20:55:40.126  Shutdown returned
    //     20:55:40.126  Application.quitting
    //
    // `Application.quitting` is LAST, and it is where everything that must reach the disk lives:
    // StatisticsStore.FlushBlocking, the settings debounce, SteamRuntime.Shutdown. So terminating
    // from here would cut off exactly the writes it was meant to run after - a player would lose
    // the session's statistics and any setting changed in it. Anything that re-enables this owes
    // it a new home: the LAST subscriber to `Application.quitting`, and nothing earlier.
    //
    // AND THE SYMPTOM IT WAS WRITTEN FOR WAS NEVER OURS. It exists because a Steam client left this
    // app in "Stopping" after every exit; that was chased to the end and the cause is not in this
    // process at all - an unrelated third-party program under the same app id hung the same client
    // the same way, while this very build, terminator included, exits cleanly on another machine.
    // So there is no known symptom left for this to treat.
    //
    // `!UNITY_EDITOR` IS NOT OPTIONAL. BH_BUILD_WIN is defined in the EDITOR too whenever a Windows
    // build profile is active - which is most of the time here - so without that guard leaving Play
    // mode would terminate Unity itself.
    //
    // TerminateProcess rather than Process.Kill: the managed call is a Mono path that IL2CPP builds
    // do not take reliably, and this has to work in the configuration that ships.

    /// <summary> Ends the process once Unity has quit, working around a Unity 6 bug that leaves the
    /// player running in the background on Windows. Windows builds only. </summary>
    public sealed class QuitProcessTerminator : MonoBehaviour
    {
        // OFF, AND IT HAS TO STAY OFF UNTIL A HANG IS ACTUALLY MEASURED. This never had a symptom
        // to treat here - the process was verified to exit on its own, in the task list and in the
        // log - and switching it on made every exit ABNORMAL: it terminates from OnApplicationQuit,
        // whose order between two MonoBehaviours is undefined, so it beat the diagnostic probe that
        // was measuring the exit and that probe's own Steam shutdown never ran at all. An experiment
        // about how the process ends cannot run with something that changes how the process ends.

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
