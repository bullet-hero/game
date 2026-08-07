using System;
using BH.SDK.Models.Enum.Meta;
using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.Values;
using NaughtyAttributes;
using UnityEngine;

namespace BH.Core.Models.Scriptables
{
    // Licensing for the resources shipped WITH the game, the counterpart of what LevelMeta
    // .ResourcesMeta does for a level's own (user-defined) resources. It deliberately does not reuse
    // ResourceMeta: that model is capped to the user-defined id range by rule, is serialized into
    // every level file, and is authored by players - none of which is true here. These are project
    // assets, edited by the game's author, never written to disk by the game.
    //
    // One asset per LICENSE, not per resource, and coverage is stated as id RANGES. A third-party
    // pack is licensed as a pack: one Kenney set covers dozens of clips under one CC0 grant, and the
    // texture presets are indices into a single atlas with no per-index asset to hang a record on.
    // A single font still gets its own asset - there the license really is per resource.
    //
    // Which resource family an asset applies to is decided by WHICH ARRAY of GameResources holds it
    // (TextureMetas/AudioMetas/FontMetas), not by a field here - so an asset cannot claim one family
    // while sitting in another's list. The Guid-keyed families (colliders, themes, effects) have no
    // list at all: they are the game's own authored numbers and colors, carrying the game's own
    // license, with no third party to credit.

    /// <summary> Where one set of the game's built-in resources came from and under what terms. </summary>
    [CreateAssetMenu(menuName = "Game/Presets/" + nameof(GameResourceMetaScriptable),
        fileName = nameof(GameResourceMetaScriptable))]
    public class GameResourceMetaScriptable : ScriptableObject
    {
        [field: SerializeField] public string Title { get; private set; } = string.Empty;
        [field: SerializeField, TextArea] public string Description { get; private set; } = string.Empty;

        /// <summary> Canonical page of the work, for attribution - the pack's own page, not a
        /// download link. </summary>
        [field: SerializeField] public string Url { get; private set; } = string.Empty;

        [field: SerializeField] public GameResourceAuthor[] Authors { get; private set; }
            = Array.Empty<GameResourceAuthor>();

        /// <summary> Terms no preset covers. Off by default - a shipped resource that needs this is
        /// the exception, and License above is what every asset normally states. </summary>
        [field: SerializeField] public bool UseCustomLicense { get; private set; }

        [field: SerializeField, DisableIf(nameof(UseCustomLicense))]
        public TypicalLicenseType License { get; private set; } = TypicalLicenseType.CC0_1_0;

        [field: SerializeField, EnableIf(nameof(UseCustomLicense))]
        public GameResourceCustomLicense CustomLicense { get; private set; } = new();

        /// <summary> The game-defined ids this asset covers, within its own resource family. </summary>
        [field: SerializeField] public GameResourceIdRange[] Ranges { get; private set; }
            = Array.Empty<GameResourceIdRange>();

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
        [field: SerializeField] public string Name { get; private set; } = string.Empty;
        [field: SerializeField] public string Url { get; private set; } = string.Empty;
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
        [field: SerializeField] public string Name { get; private set; } = string.Empty;
        [field: SerializeField] public string Url { get; private set; } = string.Empty;
        [field: SerializeField, TextArea] public string Text { get; private set; } = string.Empty;

        [field: SerializeField] public bool Aggressive { get; private set; }
        [field: SerializeField] public bool AllowsDistribution { get; private set; } = true;
        [field: SerializeField] public bool AllowsModification { get; private set; } = true;
        [field: SerializeField] public bool AllowsCommercialUse { get; private set; } = true;
        [field: SerializeField] public bool RequiresAttribution { get; private set; }
        [field: SerializeField] public bool RequiresSourceDisclosure { get; private set; }
        [field: SerializeField] public bool RequiresSameLicense { get; private set; }

        public ILicense ToLicense() => new CustomLicense(Name, Url, Text, Aggressive,
            AllowsDistribution, AllowsModification, AllowsCommercialUse,
            RequiresAttribution, RequiresSourceDisclosure, RequiresSameLicense);
    }
}
