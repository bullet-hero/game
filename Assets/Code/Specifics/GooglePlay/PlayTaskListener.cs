using BH.Shared.Logging;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.Scripting;

namespace BH.Specifics.GooglePlay
{
    // `[Preserve]` on onComplete is load-bearing (IL2CPP strips it, then NoSuchMethodError). The callback
    // arrives on Android's UI thread: every caller of Await switches back with SwitchToMainThread.

    /// <summary> Turns one <c>com.google.android.gms.tasks.Task</c> into a <see cref="UniTask"/>. </summary>
    [Preserve]
    internal sealed class PlayTaskListener : AndroidJavaProxy
    {
        private readonly UniTaskCompletionSource<AndroidJavaObject> _source = new();

        private PlayTaskListener() : base("com.google.android.gms.tasks.OnCompleteListener") { }

        /// <summary> The task's result, or null when it failed (logged). Not on the main thread. </summary>
        public static UniTask<AndroidJavaObject> Await(AndroidJavaObject task)
        {
            var listener = new PlayTaskListener();
            task.Call<AndroidJavaObject>("addOnCompleteListener", listener)?.Dispose();
            return listener._source.Task;
        }

        [Preserve]
        // ReSharper disable once InconsistentNaming - the name is Java's, not this project's.
        public void onComplete(AndroidJavaObject task)
        {
            if (task.Call<bool>("isSuccessful"))
            {
                _source.TrySetResult(task.Call<AndroidJavaObject>("getResult"));
                return;
            }

            using var exception = task.Call<AndroidJavaObject>("getException");
            BHLogger.LogWarning($"Play task failed: {exception?.Call<string>("toString")}",
                null, nameof(PlayTaskListener));
            _source.TrySetResult(null);
        }
    }
}
