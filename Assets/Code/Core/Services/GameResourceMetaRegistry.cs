using System;
using System.Collections.Generic;
using BH.Core.Models.Scriptables;
using BH.SDK.Models.Enums.Resources;

namespace BH.Core.Services
{
    // The read side of GameResources' three licensing lists. Lookup is a linear scan over the
    // family's own list rather than a prebuilt id -> asset dictionary: the assets are counted in
    // tens (one per license), while the ids they cover run into the hundreds, so a dictionary would
    // be the larger structure and would have to be rebuilt whenever a range is edited.
    //
    // A missing record is not an error. Colliders, themes and effects have no list at all, and even
    // within a covered family an id may simply be the game's own work - TryGet returning false means
    // "nothing to credit", and every caller treats it as such rather than logging.

    /// <summary> Resolves a game-defined resource id to whatever licensing asset covers it. </summary>
    public class GameResourceMetaRegistry
    {
        private static readonly IReadOnlyList<GameResourceMetaScriptable> Empty
            = Array.Empty<GameResourceMetaScriptable>();

        private readonly GameResources _gameResources;

        public GameResourceMetaRegistry(GameResources gameResources)
        {
            _gameResources = gameResources;
        }

        /// <summary> Every licensing asset declared for one resource family, in the order the author
        /// listed them. Empty for families that carry no licensing list. </summary>
        public IReadOnlyList<GameResourceMetaScriptable> GetAll(ResourceType resourceType) => resourceType switch
        {
            ResourceType.Texture => _gameResources.TextureMetas ?? Empty,
            ResourceType.Audio => _gameResources.AudioMetas ?? Empty,
            ResourceType.Font => _gameResources.FontMetas ?? Empty,
            _ => Empty,
        };

        /// <summary> True when some asset covers this resource; false means nothing to credit. </summary>
        public bool TryGet(ResourceType resourceType, int id, out GameResourceMetaScriptable entry)
        {
            foreach (var candidate in GetAll(resourceType))
            {
                if (candidate == null || !candidate.Covers(id)) continue;
                entry = candidate;
                return true;
            }
            entry = null;
            return false;
        }
    }
}
