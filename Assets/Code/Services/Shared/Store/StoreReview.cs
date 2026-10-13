using System;
using Cysharp.Threading.Tasks;

namespace BH.Services.Shared.Store
{
    // A store's rating prompt, installed through a STATIC DELEGATE by the build's store integration in
    // `Specifics.*` (a lower layer never sees a higher one). Null in every build without one.
    // Docs/Architecture/SPECIFICS_LAYER.md

    /// <summary> Asks the store this build ships through for a rating. </summary>
    public static class StoreReview
    {
        /// <summary> Installed by a store integration. Takes the profile's total clears, so the
        /// installer's throttle decides without reaching into the profile. Never throws. </summary>
        public static Func<int, UniTask> Request;
    }
}
