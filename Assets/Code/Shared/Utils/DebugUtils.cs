namespace BH.Shared.Utils
{
    public static class DebugUtils
    {
        public static bool IsDebug()
        {
#if DEBUG && !UNITY_ASSERTIONS
            // If DEBUG exists, but UNITY_ASSERTIONS is not
            return true;
#elif UNITY_ASSERTIONS
            // If Unity Assertions is active
            return true;
#elif DEVELOPMENT_BUILD
            // For Development Build
            return true;
#elif UNITY_EDITOR
            // In editor always active
            return true;
#else
            return false;
#endif
        }
    }
}