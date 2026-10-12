#if UNITY_STANDALONE && !UNITY_EDITOR
using BH.Shared.Logging;
using UnityEngine;
using UnityEngine.InputSystem;
#endif

namespace BH.Services.Shared.Controls
{
    // The mouse alone, through a layout override: IgnoreFocus would also keep keyboards and pads live in the
    // background. Why, and what to check by hand: Docs/Architecture/CONTROLS.md, "Input without focus".

    /// <summary> Keeps the mouse running while the window has no focus, so the wheel and hover reach the
    /// window under the cursor as in any desktop app. Installed in desktop players only. </summary>
    public static class MouseBackgroundInput
    {
        // The parser takes "enabled" or "disabled"; the package changelog's "off" throws.

        /// <summary> The layout override that marks every <c>Mouse</c> as able to run in the background.
        /// </summary>
        public const string Layout =
            "{ \"name\": \"MouseRunsInBackground\", \"extend\": \"Mouse\", \"runInBackground\": \"enabled\" }";

#if UNITY_STANDALONE && !UNITY_EDITOR
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install()
        {
            InputSystem.RegisterLayoutOverride(Layout);

            var mouse = Mouse.current;
            BHLogger.Log(mouse == null
                ? "[MouseBackgroundInput] no mouse yet"
                : $"[MouseBackgroundInput] '{mouse.layout}' runs in background: {mouse.canRunInBackground}");
        }
#endif
    }
}
