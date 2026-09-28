using System;
using System.Collections.Generic;
using BH.Core.Extensions;
using BH.Core.Models.Scriptables;
using BH.Core.Services;
using BH.Core.Utils;
using BH.SDK.Models.Enums.Meta;
using BH.SDK.Models.Enums.Resources;
using BH.SDK.Models.Meta;
using BH.Services.Shared;
using BH.Shared.Extensions;
using BH.Shared.Localization;
using SimpleUITK;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace BH.Services.Menu.Views
{
    // The credits screen: who made the things a level is built out of. Two sections, in this order -
    // the level's own custom resources (LevelMeta.ResourcesMeta, the attribution its author owes) and
    // then everything shipped with the game (GameResourceMetaRegistry, the attribution the game owes).
    // Each is grouped by family in the same fixed order, Textures then Audios then Fonts.
    //
    // The game half lists EVERY licensing asset, not just the ones this level happens to use.
    // Narrowing it would mean opening level.json, and metadata.json exists precisely so a level's
    // presentation costs nothing to show - a browser listing hundreds of levels cannot afford to
    // read each one's contents. These credits are owed for shipping the resources at all, not for
    // one level referencing them.
    //
    // A modal (ManagedMode.View) rather than part of LevelView: it is a wall of text nobody reads
    // while choosing a difficulty, and it must not push the play options off screen.

    public class LevelLicensesView : View
    {
        // Both sit ABOVE the 30px a credited entry's own title is drawn at, which is what makes the
        // two heading levels read as headings rather than as slightly heavier rows - the flat list
        // they replaced ran 28 and 20 against that same 30 and the family line came out smaller than
        // the entries under it.
        private const int SectionFontSize = 44;
        private const int FamilyFontSize = 34;

        private static readonly ResourceType[] FamilyOrder =
        {
            ResourceType.Texture, ResourceType.Audio, ResourceType.Font,
        };

        private readonly GameData _gameData;
        private readonly LocalizationService _localization;
        private readonly ILocalizedText _text;
        private readonly GameResourceMetaRegistry _gameResourceMeta;
        private readonly KeybindingsService _keybindings;

        private readonly ScrollView _list;
        private readonly Button _close;

        private IDisposable _backdrop;

        public LevelLicensesView(GameData gameData, GameResourceMetaRegistry gameResourceMeta,
            KeybindingsService keybindings, LocalizationService localization, ILocalizedText text,
            VisualElement root) : base(root, ManagedMode.View)
        {
            _localization = localization;
            _text = text;
            _gameData = gameData;
            _gameResourceMeta = gameResourceMeta;
            _keybindings = keybindings;

            _list = Root.Q<ScrollView>("licenses-list");
            _close = Root.Q<Button>("close");
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            _close.RegisterCallback<ClickEvent>(Close);
            _backdrop = Root.SubscribeBackdropClose(Hide);
        }

        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _close.UnregisterCallback<ClickEvent>(Close);
            _backdrop?.Dispose();
        }

        private IDisposable _cancelDisposable;

        protected override void ShowImpl()
        {
            base.ShowImpl();
            _cancelDisposable = _keybindings.SubscribeCancelWindow(Close);
            Rebuild();
        }

        protected override void HideImpl()
        {
            base.HideImpl();
            _cancelDisposable?.Dispose();
            _list.Clear();
        }

        private void Rebuild()
        {
            _list.Clear();
            AppendLevelDeclaration();
            AppendLevelResources();
            AppendGameResources();
        }

        // The level's OWN declaration, above everything it carries - it is about the level itself,
        // which has no row of its own below. Only a Yes is a fact worth a line: No and NotSpecified
        // both leave the modal as it was.
        private void AppendLevelDeclaration()
        {
            if (_gameData.MetaInfo.IsNotValid()) return;
            if (_gameData.MetaInfo.Meta.LevelAiGenerated != AiGeneration.Yes) return;

            _list.Add(CreditRowFactory.CreateRow(_text.Get("level_licenses_level-ai-generated"),
                Array.Empty<string>(), null));
        }

        private void AppendLevelResources()
        {
            if (_gameData.MetaInfo.IsNotValid()) return;

            var records = _gameData.MetaInfo.Meta.ResourcesMeta;
            if (records == null || records.Count == 0) return;

            var byFamily = new Dictionary<ResourceType, List<VisualElement>>();
            foreach (var record in records)
            {
                if (record == null) continue;
                Bucket(byFamily, record.ResourceType, CreateRecordRow(record));
            }

            AppendSection(_text.Get("level_licenses_level-resources"), byFamily, true);
        }

        private void AppendGameResources()
        {
            var byFamily = new Dictionary<ResourceType, List<VisualElement>>();
            foreach (var resourceType in FamilyOrder)
            {
                foreach (var entry in _gameResourceMeta.GetAll(resourceType))
                {
                    if (entry == null) continue;
                    Bucket(byFamily, resourceType, CreateGameResourceRow(entry));
                }
            }

            AppendSection(_text.Get("level_licenses_game-resources"), byFamily, false);
        }

        private static void Bucket(Dictionary<ResourceType, List<VisualElement>> byFamily,
            ResourceType resourceType, VisualElement row)
        {
            if (!byFamily.TryGetValue(resourceType, out var rows))
            {
                rows = new List<VisualElement>();
                byFamily.Add(resourceType, rows);
            }

            rows.Add(row);
        }

        // A section with nothing in it is not rendered at all - an empty heading reads as something
        // that failed to load rather than something a level legitimately has none of.
        //
        // BOTH HEADING LEVELS FOLD, AND THE SECTION DECIDES THE STATE OF EVERYTHING UNDER IT. The
        // level's own resources open, because they are the reason a player opened this modal at all
        // and there are rarely more than a handful; everything shipped with the game starts shut,
        // because it is the wall of text this modal was made a modal to keep out of the way - and
        // unfolding it to find three more folded families would be the same wall one click later.
        //
        // Nothing here is remembered between openings: Rebuild runs on every Show, so the state is
        // authored rather than persisted. A player who wants the game half open reopens it, which is
        // cheaper than a setting nobody would ever find.
        private void AppendSection(string title, Dictionary<ResourceType, List<VisualElement>> byFamily,
            bool expanded)
        {
            if (byFamily.Count == 0) return;

            var section = CreditRowFactory.CreateFoldoutHeader(title, SectionFontSize, expanded);
            _list.Add(section);

            foreach (var resourceType in FamilyOrder)
                AppendFamily(section, resourceType, byFamily, expanded);

            // Whatever the fixed order doesn't name (Bytes, Text) still belongs to somebody.
            foreach (var resourceType in byFamily.Keys)
            {
                if (Array.IndexOf(FamilyOrder, resourceType) >= 0) continue;
                AppendFamily(section, resourceType, byFamily, expanded);
            }
        }

        private void AppendFamily(Foldout section, ResourceType resourceType,
            Dictionary<ResourceType, List<VisualElement>> byFamily, bool expanded)
        {
            if (!byFamily.TryGetValue(resourceType, out var rows) || rows.Count == 0) return;

            var family = CreditRowFactory.CreateFoldoutHeader(
                GetFamilyTitle(resourceType), FamilyFontSize, expanded);
            section.Add(family);

            foreach (var row in rows)
                family.Add(row);
        }

        // The family heading is the resource TYPE in the plural, and the fallback keeps the old
        // English pluralization for a type the table has no entry for yet - a resource kind added
        // later still gets a heading rather than a blank one.
        private string GetFamilyTitle(ResourceType resourceType)
            => _text.GetOr("level_licenses_family_" + EnumKeys.ToKebabCase(resourceType.ToString()),
                resourceType switch
                {
                    ResourceType.Texture => "Textures",
                    ResourceType.Audio => "Audios",
                    ResourceType.Font => "Fonts",
                    _ => resourceType + "s",
                });

        private VisualElement CreateRecordRow(ResourceMeta record)
        {
            var title = _localization.Resolve(record.ResourceTitle);
            if (string.IsNullOrWhiteSpace(title))
                title = record.ResourceType.IsTypeAddressed()
                    ? _text.GetOr(EnumKeys.Key(record.ResourceType), record.ResourceType.ToString())
                    : $"{record.ResourceType} {record.ResourceId.value}";

            return CreditRowFactory.CreateRow(title, new[]
            {
                JoinAuthors(record.ResourceAuthors),
                LicensingDisplayUtils.GetShortName(record.ResourceLicense, _text),
                record.ResourceAiGenerated == AiGeneration.Yes ? _text.Get("level_licenses_ai-generated") : null,
            }, record.ResourceUrl);
        }

        private VisualElement CreateGameResourceRow(GameResourceMetaScriptable entry)
        {
            var authors = new List<string>();
            foreach (var author in entry.Authors)
            {
                if (string.IsNullOrWhiteSpace(author?.Name)) continue;
                authors.Add(author.Name);
            }

            return CreditRowFactory.CreateRow(
                string.IsNullOrWhiteSpace(entry.Title)
                    ? _text.Get("level_licenses_game-resource")
                    : entry.Title,
                new[]
                {
                    string.Join(", ", authors),
                    LicensingDisplayUtils.GetShortName(entry.ToLicense(), _text),
                },
                entry.Url);
        }

        private string JoinAuthors(IReadOnlyList<Author> authors)
        {
            if (authors == null || authors.Count == 0) return string.Empty;

            var names = new List<string>(authors.Count);
            foreach (var author in authors)
            {
                var name = _localization.Resolve(author.Name);
                if (string.IsNullOrWhiteSpace(name)) continue;
                names.Add(name);
            }

            return string.Join(", ", names);
        }

        private void Close() => Hide();
        private void Close(ClickEvent e) => Hide();
    }
}