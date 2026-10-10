#if UNITY_EDITOR
using System;
using BH.SDK.Models.Primitives;
using BH.Shared.Primitives;
using UnityEngine;

namespace BH.Core.Editor.Builtin
{
    // ONE LEVEL THE GAME SHIPS. SourceLevelId (the working copy) and BuiltinLevelId (the shipped identity,
    // stable across bakes) MUST differ. Why: Docs/Issues/BUILTIN_LEVELS_HISTORY.md
    [Serializable]
    public class BuiltinLevelBakeEntry
    {
        [Tooltip("Folder name under Assets/StreamingAssets/levels/. Latin, no spaces.")]
        [SerializeField] private string _slug;

        [Tooltip("Whether this level is shipped. An excluded entry is left entirely alone.")]
        [SerializeField] private bool _include = true;

        [Tooltip("The author's working copy in persistentData/levels/, read by Sync.")]
        [SerializeField] private SerializableGuid _sourceLevelId;

        [Tooltip("The identity the level ships under. Player statistics attach to THIS one.")]
        [SerializeField] private SerializableGuid _builtinLevelId;

        public BuiltinLevelBakeEntry() { }

        /// <summary> For tooling and tests; the inspector fills the serialized fields instead. </summary>
        public BuiltinLevelBakeEntry(string slug, Guid sourceLevelId, Guid builtinLevelId, bool include = true)
        {
            _slug = slug;
            _sourceLevelId = sourceLevelId;
            _builtinLevelId = builtinLevelId;
            _include = include;
        }

        public string Slug => _slug;
        public bool Include => _include;
        public Guid SourceLevelId => _sourceLevelId;
        public Guid BuiltinLevelId => _builtinLevelId;
        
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
