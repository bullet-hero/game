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

    /// <summary> The command line this run was launched with. </summary>
    public static class LaunchArgsResolver
    {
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
            return Environment.GetCommandLineArgs() ?? Array.Empty<string>();
#endif
        }
    }
}
