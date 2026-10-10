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
    // The credits: the level's own resources, then everything shipped with the game, each grouped by
    // family. The game half lists EVERY licensing asset (metadata.json stays cheap). A modal on purpose.

    public class LevelLicensesView : View
    {
        // Both sit above the 30px a credited entry's title is drawn at, so headings read as headings.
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

        // An empty section is not rendered. The section decides the fold state of everything under it
        // (level resources open, the game's shut) and nothing is remembered: Rebuild runs on every Show.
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