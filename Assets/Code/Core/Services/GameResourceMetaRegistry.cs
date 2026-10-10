using System;
using System.Collections.Generic;
using BH.Core.Models.Scriptables;
using BH.SDK.Models.Enums.Resources;

namespace BH.Core.Services
{
    // Read side of GameResources' licensing lists. Linear scan on purpose; TryGet false = nothing to credit.
    // Why: Docs/Architecture/RESOURCES.md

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
