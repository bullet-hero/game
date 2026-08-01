using Cysharp.Threading.Tasks;

namespace BH.Services.Shared.Utils
{
    public static class ApplicationUtils
    {
        public static async UniTask QuitAsync()
        {
            await UniTask.DelayFrame(3); // for fix error on Android, need some time to update swapchains (buggy Unity)
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            UnityEngine.Application.Quit();
#endif
        }
    }
}
