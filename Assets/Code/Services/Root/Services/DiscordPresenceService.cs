using System;
using System.Collections.Generic;
using BH.Core.Services;
using BH.Services.Shared;
using BH.Services.Shared.Build;
using BH.Services.Shared.Steam.Discord;
using BH.Shared.Localization;
using UniRx;
using VContainer.Unity;

namespace BH.Services.Root.Services
{
    // Gathers inputs from Root singletons and hands finished text to DiscordPresence (Steam builds only);
    // WHAT is shown is DiscordPresenceComposer's. Listens to screen changes and nothing finer (Discord
    // rate-limits). The timer is the session's. The text is in the player's language, so a change re-sends.

    /// <summary> Keeps the player's Discord Rich Presence in step with the screen they are on. </summary>
    public class DiscordPresenceService : IInitializable, IDisposable
    {
        private const string DiscordLinkId = "discord";

        private readonly ScopeManager _scopeManager;
        private readonly GameData _gameData;
        private readonly LevelsCache _levelsCache;
        private readonly BuildSpecService _buildSpec;
        private readonly ILocalizedText _text;
        private readonly LocalizationService _localization;
        private readonly CompositeDisposable _disposables = new(2);

        private string _scopeKey;
        private long _sessionStartUnixSeconds;

        public DiscordPresenceService(ScopeManager scopeManager, GameData gameData, LevelsCache levelsCache,
            BuildSpecService buildSpec, ILocalizedText text, LocalizationService localization)
        {
            _scopeManager = scopeManager;
            _gameData = gameData;
            _levelsCache = levelsCache;
            _buildSpec = buildSpec;
            _text = text;
            _localization = localization;
        }

        public void Initialize()
        {
            // Every build but a Steam one ends here, with nothing subscribed.
            if (!DiscordPresence.IsAvailable) return;

            _sessionStartUnixSeconds = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            _scopeManager.OnLoad.Subscribe(OnLoad).AddTo(_disposables);
            _text.LanguageChanged.Subscribe(_ => Push()).AddTo(_disposables);

            if (_scopeManager.ActiveKey != null) OnLoad(_scopeManager.ActiveKey);
        }

        public void Dispose()
        {
            _disposables.Dispose();
            DiscordPresence.Publish(null);
        }

        private void OnLoad(string key)
        {
            _scopeKey = key;
            Push();
        }

        private void Push()
        {
            string sourceId = null;
            string levelName = null;
            string directoryName = null;
            List<string> authors = null;

            var info = _gameData.MetaInfo;
            if (_scopeKey == DiscordPresenceComposer.GameScope && info.IsValid())
            {
                sourceId = _levelsCache.SourceOf(info);
                levelName = _localization.Resolve(info.Meta.LevelName);
                directoryName = info.LevelDirectory?.Name;

                if (info.Meta.LevelAuthors != null)
                {
                    authors = new List<string>(info.Meta.LevelAuthors.Count);
                    foreach (var author in info.Meta.LevelAuthors)
                        if (author != null)
                            authors.Add(_localization.Resolve(author.Name));
                }
            }

            var input = new DiscordPresenceInput(_scopeKey, _gameData.IsEditorRoundTrip, sourceId, levelName,
                authors, directoryName, _sessionStartUnixSeconds, _buildSpec.Spec.SteamAppId, DiscordInviteUrl());

            DiscordPresence.Publish(DiscordPresenceComposer.Compose(input, _text.Get));
        }

        private string DiscordInviteUrl()
        {
            foreach (var link in _buildSpec.CommunityLinks)
                if (link.Id == DiscordLinkId)
                    return link.UrlFor(_localization.Current);

            return null;
        }
    }
}