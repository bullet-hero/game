#if UNITY_EDITOR
using System;
using BH.SDK.Models.Primitives;
using UnityEngine;

namespace BH.Core.Editor.Builtin
{
    // ONE LEVEL THE GAME SHIPS, and the two ids are the whole of why this type is not just a slug.
    //
    // SourceLevelId is the author's working copy, the folder in persistentData that Sync reads.
    // BuiltinLevelId is the identity the level ships under - and therefore the one every player's
    // statistics and story progress attach to. THEY MUST DIFFER: sharing one would make the author's
    // own working copy and the shipped level the same level to the game, pointing both at a single
    // stats/<levelId>.json on the machine of the person most likely to have both installed.
    //
    // A builtin id must also be STABLE ACROSS BAKES - it comes from the git-tracked metadata.json and
    // is never regenerated, because a rebake that changed it would wipe every player's progress on
    // update.
    [Serializable]
    public class BuiltinLevelBakeEntry
    {
        [Tooltip("Folder name under Assets/StreamingAssets/levels/. Latin, no spaces.")]
        [SerializeField] private string _slug;

        [Tooltip("Whether this level is shipped. An excluded entry is left entirely alone.")]
        [SerializeField] private bool _include = true;

        [Tooltip("The author's working copy in persistentData/levels/, read by Sync.")]
        [SerializeField] private string _sourceLevelId;

        [Tooltip("The identity the level ships under. Player statistics attach to THIS one.")]
        [SerializeField] private string _builtinLevelId;

        public BuiltinLevelBakeEntry() { }

        /// <summary> For tooling and tests; the inspector fills the serialized fields instead. </summary>
        public BuiltinLevelBakeEntry(string slug, string sourceLevelId, string builtinLevelId,
            bool include = true)
        {
            _slug = slug;
            _sourceLevelId = sourceLevelId;
            _builtinLevelId = builtinLevelId;
            _include = include;
        }

        public string Slug => _slug;
        public bool Include => _include;
        public string SourceLevelIdRaw => _sourceLevelId;
        public string BuiltinLevelIdRaw => _builtinLevelId;

        public bool TryGetSourceLevelId(out LevelId id) => TryParse(_sourceLevelId, out id);
        public bool TryGetBuiltinLevelId(out LevelId id) => TryParse(_builtinLevelId, out id);

        private static bool TryParse(string raw, out LevelId id)
        {
            id = LevelId.Null;
            if (string.IsNullOrWhiteSpace(raw) || !Guid.TryParse(raw, out var guid)) return false;

            id = new LevelId(guid);
            return true;
        }
    }
}
#endif
