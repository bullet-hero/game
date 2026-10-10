using System;
using UnityEngine;

namespace BH.Services.Shared.Build
{
    // Addressed by a STRING id, so a new per-build image is an inspector row rather than a new field. The id
    // is what a screen asks for and must stay stable; the asset behind it may differ per spec.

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
