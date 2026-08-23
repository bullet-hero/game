using System;
using UnityEngine;

namespace BH.Services.Shared.Build
{
    // An asset that belongs to ONE build: a store badge, a channel's logo, a rating mark a single
    // storefront requires, a splash image. Addressed by a STRING id rather than by a typed field per
    // use, so a new per-build image is an inspector row instead of a new field on this class, a new
    // property on the service and a merge conflict in the scene.
    //
    // The id is what a screen asks for, so it is the thing that must stay stable; the asset behind
    // it is free to differ per spec, which is the whole point. An id nothing asks for costs a
    // reference in one asset and nothing else.

    /// <summary> One named asset this build carries. </summary>
    [Serializable]
    public class BuildSpecAssetEntry
    {
        [SerializeField] private string _id;
        [SerializeField] private UnityEngine.Object _asset;

        /// <summary> The name a screen looks this up by - kebab-case, `store-badge`. </summary>
        public string Id => _id;

        public UnityEngine.Object Asset => _asset;
    }
}
