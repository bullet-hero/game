using System;
using System.Collections.Generic;
using BH.SDK.Models.Enums.Meta;
using UnityEngine;

namespace BH.GameEditor
{
    // Where a licence can be READ is presentation, not format: the address changes when a steward moves their
    // site, so it lives beside the editor, not in the SDK. An asset, not a code table: urls change on someone
    // else's schedule. A type with no row has no button.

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
