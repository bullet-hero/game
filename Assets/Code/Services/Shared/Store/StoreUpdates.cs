using System;
using Cysharp.Threading.Tasks;

namespace BH.Services.Shared.Store
{
    // A store's in-app update, installed through a STATIC DELEGATE by the build's store integration in
    // `Specifics.*` (a lower layer never sees a higher one). Null in every build without one.
    // Docs/Architecture/SPECIFICS_LAYER.md

    /// <summary> The update the store this build ships through has downloaded. </summary>
    public static class StoreUpdates
    {
        /// <summary> Installed by a store integration. True when a downloaded update waits to be
        /// installed; otherwise may start a background download and answers false. Never throws. </summary>
        public static Func<UniTask<bool>> Check;

        /// <summary> Installed beside <see cref="Check"/>. Restarts into the downloaded update. </summary>
        public static Action Complete;
    }
}
