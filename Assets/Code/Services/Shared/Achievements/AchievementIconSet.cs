using System;
using System.Collections.Generic;
using UnityEngine;

namespace BH.Services.Shared.Achievements
{
    // Filled by Tools/Achievements/Fill Icon Set from the sprites named after each id; the catalog never
    // names a file. The sprites share one Sprite Atlas, so a screen of rows draws from one texture.

    /// <summary> Every achievement's icon, by id, plus the icon of a secret one. </summary>
    [CreateAssetMenu(fileName = "AchievementIcons", menuName = "Bullet Hero/Achievement Icons")]
    public sealed class AchievementIconSet : ScriptableObject
    {
        [Serializable]
        public struct Entry
        {
            public string Id;
            public Sprite Icon;
        }

        [SerializeField] private List<Entry> _entries = new();
        [SerializeField] private Sprite _hidden;

        private Dictionary<string, Sprite> _byId;

        public IReadOnlyList<Entry> Entries => _entries;

        /// <summary> What a secret achievement shows until it unlocks. </summary>
        public Sprite Hidden => _hidden;

        public bool TryGet(string id, out Sprite icon)
        {
            if (_byId == null)
            {
                _byId = new Dictionary<string, Sprite>(_entries.Count, StringComparer.Ordinal);
                foreach (var entry in _entries)
                    if (!string.IsNullOrEmpty(entry.Id) && entry.Icon != null)
                        _byId[entry.Id] = entry.Icon;
            }

            return _byId.TryGetValue(id, out icon);
        }

#if UNITY_EDITOR
        /// <summary> Replaces the whole set. The filler's door; nothing at runtime writes it. </summary>
        public void EditorAssign(List<Entry> entries, Sprite hidden)
        {
            _entries = entries;
            _hidden = hidden;
            _byId = null;
        }
#endif
    }
}
