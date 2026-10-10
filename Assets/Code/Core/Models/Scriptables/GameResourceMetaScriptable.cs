using System;
using BH.SDK.Models.Enums.Meta;
using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.Values;
using NaughtyAttributes;
using UnityEngine;

namespace BH.Core.Models.Scriptables
{
    // Licensing for resources shipped WITH the game (not ResourceMeta: capped to the user range, in level
    // files). One asset per LICENSE, coverage as id RANGES; the family is decided by WHICH GameResources
    // array holds it.

    /// <summary> Where one set of the game's built-in resources came from and under what terms. </summary>
    [CreateAssetMenu(menuName = "Game/Presets/" + nameof(GameResourceMetaScriptable),
        fileName = nameof(GameResourceMetaScriptable))]
    public class GameResourceMetaScriptable : ScriptableObject
    {
        [SerializeField] private string _title = string.Empty;
        public string Title => _title;
        [SerializeField, TextArea] private string _description = string.Empty;
        public string Description => _description;

        /// <summary> Canonical page of the work, for attribution - the pack's own page, not a
        /// download link. </summary>
        [SerializeField] private string _url = string.Empty;
        public string Url => _url;

        [SerializeField] private GameResourceAuthor[] _authors = Array.Empty<GameResourceAuthor>();
        public GameResourceAuthor[] Authors => _authors;

        /// <summary> Terms no preset covers. Off by default - a shipped resource that needs this is
        /// the exception, and License above is what every asset normally states. </summary>
        [SerializeField] private bool _useCustomLicense;
        public bool UseCustomLicense => _useCustomLicense;

        [SerializeField, DisableIf(nameof(UseCustomLicense))] private TypicalLicenseType _license = TypicalLicenseType.CC0_1_0;
        public TypicalLicenseType License => _license;

        [SerializeField, EnableIf(nameof(UseCustomLicense))] private GameResourceCustomLicense _customLicense = new();
        public GameResourceCustomLicense CustomLicense => _customLicense;

        /// <summary> The game-defined ids this asset covers, within its own resource family. </summary>
        [SerializeField] private GameResourceIdRange[] _ranges = Array.Empty<GameResourceIdRange>();
        public GameResourceIdRange[] Ranges => _ranges;

        public bool Covers(int id)
        {
            foreach (var range in Ranges)
            {
                if (range.Contains(id)) return true;
            }
            return false;
        }

        /// <summary> These terms as the SDK's own license model, so UI can render a built-in
        /// resource's license through exactly the same path as a level resource's. </summary>
        public ILicense ToLicense() => UseCustomLicense
            ? CustomLicense.ToLicense()
            : new TypicalLicense(License);
    }

    [Serializable]
    public class GameResourceAuthor
    {
        [SerializeField] private string _name = string.Empty;
        public string Name => _name;
        [SerializeField] private string _url = string.Empty;
        public string Url => _url;
    }

    /// <summary> Inclusive id range within one resource family. </summary>
    [Serializable]
    public struct GameResourceIdRange
    {
        public int From;
        public int To;

        public GameResourceIdRange(int from, int to)
        {
            From = from;
            To = to;
        }

        public bool Contains(int id) => id >= From && id <= To;
    }

    // CustomLicense's fields, flattened: ILicense is polymorphic and Unity serializes neither an
    // interface nor a Newtonsoft-driven type discriminator, so the inspector needs plain fields and
    // ToLicense() rebuilds the real model from them.

    /// <summary> Editor-side mirror of the SDK's CustomLicense. </summary>
    [Serializable]
    public class GameResourceCustomLicense
    {
        [SerializeField] private string _name = string.Empty;
        public string Name => _name;
        [SerializeField] private string _url = string.Empty;
        public string Url => _url;
        [SerializeField, TextArea] private string _text = string.Empty;
        public string Text => _text;

        public ILicense ToLicense() => new CustomLicense(Name, Url, Text);
    }
}
