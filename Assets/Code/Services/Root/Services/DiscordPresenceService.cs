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
    // THE GAME HALF OF RICH PRESENCE: it reads what the player is doing and hands finished text to
    // `DiscordPresence`, which only the Steam builds answer. Every decision about WHAT is shown lives
    // in `DiscordPresenceComposer` (tested); this type only gathers the inputs, from Root singletons
    // alone, so it never needs a screen's container.
    //
    // IT LISTENS TO SCREEN CHANGES AND NOTHING FINER - a death-heavy run restarts every few seconds,
    // and Discord rate-limits activity updates. The timer is the SESSION's, taken once when this
    // service starts: it is how long the player has been in the game, so no screen change, restart or
    // language change moves it. `ScopeManager.OnLoad` fires before the new screen's
    // scope is built, which is fine: `GameData` is set by the menu before it loads "Game", and the
    // editor never names its level anyway.
    //
    // THE TEXT IS IN THE PLAYER'S LANGUAGE, because Discord shows a presence exactly as sent and
    // cannot translate it per viewer. A language change re-sends it.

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