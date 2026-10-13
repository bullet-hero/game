using UnityEngine;

namespace BH.Specifics.GooglePlay
{
    /// <summary> The activity every Play API call is given. </summary>
    internal static class PlayActivity
    {
        /// <summary> <c>UnityPlayer.currentActivity</c>; the caller disposes it. </summary>
        public static AndroidJavaObject Current()
        {
            using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            return player.GetStatic<AndroidJavaObject>("currentActivity");
        }
    }
}
