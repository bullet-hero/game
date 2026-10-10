using System;

namespace BH.Services.Shared.Launch
{
    // The Editor's process line describes UNITY, so it reads `Services.Editor`'s LaunchArgsScriptable through
    // a STATIC DELEGATE (an Editor assembly may see this one, never the reverse). Why:
    // Docs/LAUNCH-ARGUMENTS.md

    // An Android app starts by an intent, so `Specifics.Android` installs a reader of its string extra here
    // (same shape as NativeStorageProvider); its tokens are appended to the process line.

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
