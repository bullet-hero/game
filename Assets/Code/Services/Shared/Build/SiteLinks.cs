using System;
using UnityEngine;

namespace BH.Services.Shared.Build
{
    // ONE LINK ON EVERY BUILD AND EVERY CHANNEL, Steam included. Which store a player should update
    // through is the site's question, not the client's: its download page holds every channel's link,
    // so a build never has to know where else it is sold - and a channel added later needs no update
    // of the builds already out there, which is exactly the audience this link is for.
    //
    // THE BASE IS A CONSTANT rather than read from Assets/Settings/Build/CommunityLink_website.asset:
    // that asset is reachable only through a BuildSpec's own list, which a channel is free to leave
    // it out of. An update window that could lose its link on one channel is not one.

    /// <summary> The addresses of the game's own site, and the one guarded way to open them. </summary>
    public static class SiteLinks
    {
        /// <summary> The site's root, ending in a slash. </summary>
        public const string Base = "https://bullethero.space/";

        // The UI languages that SHIP, which is what the site has pages for. Anything else a device can
        // report (uk, pt, zh-Hans, ...) reads the English page rather than a 404.
        private static readonly string[] SiteLanguages = { "en", "ru" };
        private const string FallbackLanguage = "en";

        /// <summary> The download page for a language code, normalised to one the site has. </summary>
        public static string Download(string language) => Base + SiteLanguage(language) + "/download";

        /// <summary> The game's own privacy policy, a note on the site. The site's and the server's are separate notes. </summary>
        public const string GamePrivacyPolicy = "game-privacy-policy";

        /// <summary> A page under the site's notes for a language code, normalised to one the site has. </summary>
        public static string Note(string language, string name) => Base + SiteLanguage(language) + "/notes/" + name;

        /// <summary> A docs page for a language code - <paramref name="path"/> as the site routes it,
        /// e.g. <c>editor/reference/video-export</c>. </summary>
        public static string Docs(string language, string path) => Base + SiteLanguage(language) + "/docs/" + path;

        /// <summary> A language code reduced to one the site has a page for; English otherwise. </summary>
        public static string SiteLanguage(string language)
        {
            if (string.IsNullOrEmpty(language)) return FallbackLanguage;

            // "ru-RU" and "ru" are one page; the region never changes which one.
            var dash = language.IndexOf('-');
            var primary = (dash > 0 ? language.Substring(0, dash) : language).ToLowerInvariant();

            foreach (var shipped in SiteLanguages)
                if (primary == shipped)
                    return shipped;

            return FallbackLanguage;
        }

        /// <summary> Opens an address in the browser, and only an https one - anything else is dropped. </summary>
        public static bool Open(string url)
        {
            if (string.IsNullOrEmpty(url) || !url.StartsWith("https://", StringComparison.Ordinal)) return false;

            Application.OpenURL(url);
            return true;
        }
    }
}