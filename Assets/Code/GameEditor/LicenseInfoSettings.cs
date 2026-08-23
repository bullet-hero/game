using System;
using System.Collections.Generic;
using BH.SDK.Models.Enums.Meta;
using UnityEngine;

namespace BH.GameEditor
{
    // WHERE A LICENCE CAN BE READ IS NOT SOMETHING THE FORMAT KNOWS. `TypicalLicenseType` is an
    // identity the level file stores; the address of the text behind it is presentation, it changes
    // when a licence steward moves their site, and it belongs to no level. So it lives beside the
    // editor rather than in the SDK - the same split `EditorSettings` already makes against
    // `LevelRules`.
    //
    // The addresses were the enum's own doc comments, which is exactly the problem this replaces: a
    // url in a `///` is readable by a developer holding the source and by nobody else, so the author
    // choosing "CC BY-NC-SA 4.0" in the editor had no way to find out what they were agreeing to.
    //
    // AN ASSET RATHER THAN A TABLE IN CODE, because a licence url is content that changes on someone
    // else's schedule: correcting one must not need a rebuild, and adding a licence the game does not
    // ship yet must not need a code change either. A type with no row simply has no button - the
    // absence is the answer for `Proprietary`, which has no public text by definition.

    /// <summary> Where each shipped licence can be read. </summary>
    [CreateAssetMenu(menuName = "Game/GameEditor/" + nameof(LicenseInfoSettings),
        fileName = nameof(LicenseInfoSettings))]
    public class LicenseInfoSettings : ScriptableObject
    {
        [SerializeField] private Entry[] _licenses = Array.Empty<Entry>();

        /// <summary> Every licence this asset knows an address for. </summary>
        public IReadOnlyList<Entry> Licenses => _licenses;

        // Linear over ~20 rows, looked up once per selection change rather than per frame - a
        // dictionary built at load would be a second copy of the same twenty entries, invalidated by
        // every inspector reload, to save nothing measurable.

        /// <summary> The address of <paramref name="type"/>'s text, or false when it has none. </summary>
        public bool TryGetUrl(TypicalLicenseType type, out string url)
        {
            for (var i = 0; i < _licenses.Length; i++)
            {
                if (_licenses[i].Type != type) continue;

                url = _licenses[i].Url;
                return !string.IsNullOrWhiteSpace(url);
            }

            url = null;
            return false;
        }

        [Serializable]
        public struct Entry
        {
            [SerializeField] private TypicalLicenseType _type;
            [SerializeField] private string _url;

            public TypicalLicenseType Type => _type;

            /// <summary> Empty for a licence with no public text - `Proprietary` is the only one. </summary>
            public string Url => _url;
        }
    }
}
