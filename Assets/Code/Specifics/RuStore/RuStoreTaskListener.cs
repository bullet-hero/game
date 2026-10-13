using BH.Shared.Logging;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.Scripting;

namespace BH.Specifics.RuStore
{
    // RuStore's own ru.rustore.sdk.core.tasks.Task, not Google's: two listeners, no onComplete.
    // `[Preserve]` on both callbacks is load-bearing (IL2CPP strips them, then NoSuchMethodError).

    /// <summary> Turns one <c>ru.rustore.sdk.core.tasks.Task</c> into a <see cref="UniTask"/>. </summary>
    internal static class RuStoreTaskListener
    {
        /// <summary> The task's result, or null when it failed (logged). Resumes on the main
        /// thread. </summary>
        public static async UniTask<AndroidJavaObject> Await(AndroidJavaObject task)
        {
            var source = new UniTaskCompletionSource<AndroidJavaObject>();
            task.Call<AndroidJavaObject>("addOnSuccessListener", new SuccessListener(source))?.Dispose();
            task.Call<AndroidJavaObject>("addOnFailureListener", new FailureListener(source))?.Dispose();
            var result = await source.Task;
            await UniTask.SwitchToMainThread();
            return result;
        }

        [Preserve]
        private sealed class SuccessListener : AndroidJavaProxy
        {
            private readonly UniTaskCompletionSource<AndroidJavaObject> _source;

            public SuccessListener(UniTaskCompletionSource<AndroidJavaObject> source)
                : base("ru.rustore.sdk.core.tasks.OnSuccessListener") => _source = source;

            [Preserve]
            // ReSharper disable once InconsistentNaming - the name is Java's, not this project's.
            public void onSuccess(AndroidJavaObject result) => _source.TrySetResult(result);
        }

        [Preserve]
        private sealed class FailureListener : AndroidJavaProxy
        {
            private readonly UniTaskCompletionSource<AndroidJavaObject> _source;

            public FailureListener(UniTaskCompletionSource<AndroidJavaObject> source)
                : base("ru.rustore.sdk.core.tasks.OnFailureListener") => _source = source;

            [Preserve]
            // ReSharper disable once InconsistentNaming - the name is Java's, not this project's.
            public void onFailure(AndroidJavaObject throwable)
            {
                using (throwable)
                {
                    using var type = throwable?.Call<AndroidJavaObject>("getClass");
                    var name = type?.Call<string>("getName");
                    var message = throwable?.Call<string>("getMessage");
                    BHLogger.Log($"RuStore task failed: {name}: {message}", null,
                        nameof(RuStoreTaskListener));
                }

                _source.TrySetResult(null);
            }
        }
    }
}