using System;
using BH.Shared.Logging;
using UnityEngine;

namespace BH.Services.Shared.Build
{
    // One row of the Community tab. It is an asset of its own rather than a struct inside the
    // channel, because the SAME link appears in several channels - Discord is on every one of them -
    // and a per-channel copy is a url to fix in five places the day the invite changes.
    //
    // The texts are not here: they resolve from the string table through CommunityKeys, so a link
    // reads in the player's language and a translator never opens Unity.
    //
    // THE URL MAY BE LOCALIZED, BUT ONLY AS A DIFFERENT PAGE OF THE SAME SITE. The public docs live
    // at `/<lang>/docs`, so the link a Russian player opens is a different address from the English
    // one - that is language, and it lives here as one address per language code with `_url` as the
    // fallback for every language not listed. A channel that needs a different SITE (a Russian
    // storefront pointing at a Russian community) is still a different asset in a different channel,
    // which is a decision about distribution rather than about language.

    /// <summary> An external link shown on the editor's Community tab. </summary>
    [CreateAssetMenu(menuName = "Game/Distribution/" + nameof(CommunityLinkAsset),
        fileName = nameof(CommunityLinkAsset))]
    public class CommunityLinkAsset : ScriptableObject
    {
        [SerializeField] private string _id;
        [SerializeField] private string _url;
        [SerializeField] private CommunityLinkUrl[] _localizedUrls = Array.Empty<CommunityLinkUrl>();
        [SerializeField] private Sprite _icon;

        /// <summary> A single kebab-case segment - `discord`, `github-sdk`. It is what the title and
        /// description keys are built from, so renaming it orphans two table entries. </summary>
        public string Id => _id;

        /// <summary> The address for any language without its own entry. </summary>
        public string Url => _url;

        /// <summary> Per-language addresses that override <see cref="Url"/>. May be empty. </summary>
        public CommunityLinkUrl[] LocalizedUrls => _localizedUrls;

        /// <summary> The address opened for <paramref name="languageCode"/>: its own entry when one is
        /// authored and non-empty, <see cref="Url"/> otherwise. </summary>
        public string UrlFor(string languageCode)
        {
            if (_localizedUrls != null)
                foreach (var entry in _localizedUrls)
                    if (entry != null && entry.LanguageCode == languageCode && !string.IsNullOrWhiteSpace(entry.Url))
                        return entry.Url;
            return _url;
        }

        /// <summary> The row's icon, or null - a row without one is laid out without the slot rather
        /// than with an empty square. </summary>
        public Sprite Icon => _icon;

        public string TitleKey => CommunityKeys.Title(_id);
        public string DescriptionKey => CommunityKeys.Description(_id);

#if UNITY_EDITOR
        // An id typed into an inspector has no compiler behind it, and a malformed one fails
        // SILENTLY at runtime - the row falls back to showing the id, which looks like a missing
        // translation rather than a broken key. The one moment it can be caught is the edit itself.
        private void OnValidate()
        {
            if (string.IsNullOrEmpty(_id)) return;
            if (CommunityKeys.IsValidId(_id, out var reason)) return;

            BHLogger.LogWarning<CommunityLinkAsset>(
                $"{name}: {reason}. Its title and description keys will never resolve.", this);
        }
#endif
    }

    /// <summary> One language's address for a <see cref="CommunityLinkAsset"/>. </summary>
    [Serializable]
    public class CommunityLinkUrl
    {
        [SerializeField] private string _languageCode;
        [SerializeField] private string _url;

        public CommunityLinkUrl() { }

        public CommunityLinkUrl(string languageCode, string url)
        {
            _languageCode = languageCode;
            _url = url;
        }

        /// <summary> The same code the rest of the game uses - `en`, `ru`. </summary>
        public string LanguageCode => _languageCode;

        public string Url => _url;
    }
}