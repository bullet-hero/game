using BH.Services.Shared.Storage;
using UnityEngine;

namespace BH.Specifics.Android
{
    // THE ANDROID HALF OF `NativeStorageProvider`, installed into it rather than called from it.
    // `Services` cannot name this assembly - it sits above - so the only way down is to reach up
    // from here on startup. Same shape, same reason and same timing as `SteamWorkshopInstaller`.
    //
    // `BeforeSceneLoad` because `RootScope` builds its container in the first scene's `Awake`, and
    // `Services.GameEditor`'s views read the provider's availability while building their buttons.
    // This is the latest hook still ahead of both.
    //
    // NOTHING NATIVE IS TOUCHED HERE. `SafNative` resolves its `AndroidJavaClass` and the Activity
    // lazily, on the first real question, so a session that never opens a picker never attaches a
    // thread or crosses JNI at all - the same laziness `SteamRuntime` keeps for the Steam client.
    //
    // `SubsystemRegistration` IS LOAD-BEARING, not tidiness: Enter Play Mode has domain reload
    // disabled in this project, so a static set in one Play session is still set in the next one -
    // pointing at a `SafCallbackHelper` whose `GameObject` was destroyed with the previous session,
    // which makes every picker after the first hang on an await nothing can complete.

    /// <summary> Installs Android storage into the seam `Services` owns. </summary>
    internal static class AndroidStorageInstaller
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetForSession()
        {
            NativeStorageProvider.Native = null;
            SafCallbackHelper.ResetForSession();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install()
            => NativeStorageProvider.Native = new AndroidNativeStorage(new SafNative());
    }
}
