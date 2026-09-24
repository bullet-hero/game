using System;

namespace BH.Services.Shared.Launch
{
    // THE PLAYER AND THE EDITOR ANSWER FROM DIFFERENT PLACES, and that is the whole of this type.
    //
    // In a PLAYER the answer is the process's own command line, which is what a shortcut, a Steam
    // launch option or a terminal handed the executable. There is nothing else it could be.
    //
    // In the EDITOR `Environment.GetCommandLineArgs()` describes UNITY - `-projectPath`, whatever
    // the IDE appended, whatever the hub passed - and none of it was typed with this game in mind.
    // Parsing it would also mean an author has to RESTART the Editor to try a launch. So the Editor
    // reads an override asset instead (`Services.Editor`'s `LaunchArgsScriptable`), installed here
    // by a delegate, and reads the process's line NEVER: an Editor session with no override has no
    // launch arguments at all, which is exactly what Play mode should behave like by default.
    //
    // A STATIC DELEGATE rather than a service, for the reason `BuildSpecResolver` already carries:
    // the resolution lives in an Editor-only assembly, and the direction of that reference is
    // fixed - it may see this one, this one may never see it.

    // A PHONE HAS NO COMMAND LINE, and that is what the second seam is for. An Android app is
    // started by an intent, so `Environment.GetCommandLineArgs()` holds nothing typed by anyone;
    // `Specifics.Android` installs a reader of the intent's own string extra here instead, and its
    // tokens are appended to whatever the process line held. `Specifics` sits above this layer, so
    // a delegate is the only way down - same shape as `NativeStorageProvider`.

    /// <summary> The command line this run was launched with. </summary>
    public static class LaunchArgsResolver
    {
        /// <summary> Installed by a platform that launches without a command line. Answers the
        /// tokens it carried instead, or null for none. Never consulted in the Editor. </summary>
        public static Func<string[]> PlatformArgs;

#if UNITY_EDITOR
        /// <summary> Installed by <c>Services.Editor</c> on every domain load. Answers null when no
        /// override asset exists or the author has it turned off. </summary>
        public static Func<string[]> EditorArgs;
#endif

        /// <summary> The tokens to parse. Never null. </summary>
        public static string[] Resolve()
        {
#if UNITY_EDITOR
            var editor = EditorArgs;
            return editor?.Invoke() ?? Array.Empty<string>();
#else
            var process = Environment.GetCommandLineArgs() ?? Array.Empty<string>();
            var platform = PlatformArgs?.Invoke();
            if (platform == null || platform.Length == 0) return process;

            var merged = new string[process.Length + platform.Length];
            process.CopyTo(merged, 0);
            platform.CopyTo(merged, process.Length);
            return merged;
#endif
        }
    }
}
