using System.Collections.Generic;
using System.Text;
using BH.Core.Services;
using BH.SDK.Models.Enums.Values;
using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.Primitives.Resources;
using BH.SDK.Models.Values;
using BH.Services.Shared;
using BH.Shared.Localization;
using BH.Shared.Extensions;
using SimpleUITK;
using UniRx;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.ViewsUnmanaged
{
    // Read-only on purpose, and not because building the view was easier that way. FontCharacters is
    // advisory data with exactly one writer - FontCharacterService (via the gen_font_cache
    // generator), which is the only thing that can guarantee a third-party tool would produce the
    // byte-identical set. A second, hand-editable writer here would make the hint disagree with
    // itself for no gain, so this tab shows what the level currently carries and nothing more.
    //
    // Rows are hand-built rather than templated (unlike the Rules tab's RuleIssueItem): a row is a
    // header plus one body label, with nothing to arrange in UI Builder.

    /// <summary>
    /// The Level Settings "Font Cache" tab: a read-only dump of
    /// <see cref="BH.SDK.Models.Hints.LevelHints.FontCharacters"/> - which glyphs each font
    /// is warmed with, per language.
    /// </summary>
    public class LevelFontCacheView : View
    {
        private readonly GameData _gameData;
        private readonly ILocalizedText _loc;
        private readonly RegistryManager _registryManager;
        private readonly ResourceManager _resourceManager;

        private readonly Button _refresh;
        private readonly Label _status;
        private readonly ListView _list;

        // ListView needs an IList itemsSource it can index, and the model side is a Dictionary with
        // no stable order - so this is a rebuilt, id-sorted snapshot rather than an alias.
        private readonly List<Entry> _entries = new();

        private readonly CompositeDisposable _disposables = new(4);

        public LevelFontCacheView(GameData gameData, RegistryManager registryManager,
            ResourceManager resourceManager, ILocalizedText loc, VisualElement root) : base(root)
        {
            _loc = loc;
            _gameData = gameData;
            _registryManager = registryManager;
            _resourceManager = resourceManager;

            _refresh = Root.Q<Button>("fontcache-refresh");
            _status = Root.Q<Label>("fontcache-status");
            _list = Root.Q<ListView>("fontcache-list");

            _list.itemsSource = _entries;
            _list.makeItem = MakeItem;
            _list.bindItem = BindItem;
            _list.selectionType = SelectionType.None;
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            _refresh.SubscribeCallback<ClickEvent>(OnRefreshClicked).AddTo(_disposables);
        }
        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _disposables.Dispose();
        }
        // A tab: ButtonMaskGroupWrapper hides it whenever another one is picked, so it leaves the
        // panel while unselected, and anything it schedules waits for the next show.
        // Docs/Plans/UI_PANEL_COST_PLAN.md sets the conditions.
        protected override bool DetachWhenHidden => true;

        protected override void ShowImpl()
        {
            base.ShowImpl();
            Refresh();
        }

        private void OnRefreshClicked(ClickEvent evt) => Refresh();

        // Always the level's own cache, never the active object scope's: a Prefab template has no
        // FontCharacters of its own - the hint describes the file a player loads, and a placement's
        // text is materialized into the level long before that.
        private void Refresh()
        {
            _entries.Clear();

            if (!_gameData.ValidLevel)
            {
                _list.RefreshItems();
                _status.text = _loc.Get("editor_font-cache_no-level");
                return;
            }

            var cache = _gameData.Level.Hints?.FontCharacters;
            if (cache != null)
            {
                foreach (var (fontResourceId, cached) in cache)
                {
                    if (cached == null) continue;
                    _entries.Add(new Entry(fontResourceId, GetFontName(fontResourceId), cached.Characters, _loc));
                }
                _entries.Sort((a, b) => a.FontResourceId.value.CompareTo(b.FontResourceId.value));
            }

            _list.RefreshItems();
            _status.text = BuildStatus();
        }

        private string BuildStatus()
        {
            if (_entries.Count == 0) return _loc.Get("editor_font-cache_empty");

            var characters = 0;
            foreach (var entry in _entries) characters += entry.TotalCharacters;
            return _loc.Get("editor_font-cache_summary", _entries.Count, characters);
        }

        // A cache entry can outlive the font it names (the hint is never recomputed on load, and
        // removing a font doesn't touch it), and a font the level still declares may have failed to
        // load - two different absences, both of which the id map answers with nothing.
        private string GetFontName(FontResourceId fontResourceId)
        {
            if (fontResourceId.IsUserDefined())
            {
                if (!_gameData.Level.Resources.Fonts.ContainsKey(fontResourceId))
                    return _loc.Get("editor_font-cache_missing-font");
                return _registryManager.TryGetResourceId_Font(fontResourceId, out var resourceId)
                    ? _resourceManager.GetUri(resourceId)
                    : _loc.Get("editor_search_not-loaded");
            }
            return _registryManager.Fonts.TryGetFont(fontResourceId, out var font) ? font.name : "?";
        }

        private static VisualElement MakeItem()
        {
            var row = new VisualElement();
            row.AddToClassList("container1");
            row.style.flexDirection = FlexDirection.Column;
            row.style.paddingLeft = 8;
            row.style.paddingRight = 8;
            row.style.paddingTop = 4;
            row.style.paddingBottom = 4;
            row.Add(CreateLabel("fontcache-header", 26));
            row.Add(CreateLabel("fontcache-body", 22));
            return row;
        }

        private void BindItem(VisualElement element, int index)
        {
            var entry = _entries[index];
            // Name plus id: the id is what the Resources tab lists it under.
            element.Q<Label>("fontcache-header").text = $"{entry.Name} ({entry.FontResourceId})";
            element.Q<Label>("fontcache-body").text = entry.Body;
        }

        private static Label CreateLabel(string name, int fontSize)
        {
            var label = new Label { name = name };
            label.AddToClassList("text1");
            label.style.flexGrow = 1;
            label.style.flexShrink = 1;
            label.style.fontSize = fontSize;
            label.style.whiteSpace = WhiteSpace.Normal;
            label.style.unityTextAlign = TextAnchor.UpperLeft;
            return label;
        }

        private readonly struct Entry
        {
            public readonly FontResourceId FontResourceId;
            public readonly string Name;
            public readonly string Body;
            public readonly int TotalCharacters;

            public Entry(FontResourceId fontResourceId, string name, IString characters,
                ILocalizedText loc)
            {
                FontResourceId = fontResourceId;
                Name = name;
                Body = Describe(characters, out var total, loc);
                TotalCharacters = total;
            }

            // The set is an IString, not a bare string, so a localized level warms per language -
            // one line per language here, and a single "any language" line when it is not localized.
            private static string Describe(IString characters, out int total, ILocalizedText loc)
            {
                total = 0;
                if (characters == null) return loc.Get("editor_font-cache_none");

                switch (characters.GetModelType())
                {
                    case StringType.Value:
                    {
                        var value = ((StringValue)characters).Value ?? string.Empty;
                        total = value.Length;
                        return loc.Get("editor_font-cache_any-language", value.Length, value);
                    }
                    case StringType.Localized:
                    {
                        var strings = ((StringLocalized)characters).Strings;
                        if (strings == null || strings.Count == 0)
                            return loc.Get("editor_font-cache_none");

                        var builder = new StringBuilder();
                        for (var i = 0; i < strings.Count; i++)
                        {
                            var language = strings[i];
                            if (language == null) continue;

                            var value = language.Value ?? string.Empty;
                            total += value.Length;

                            if (builder.Length > 0) builder.Append('\n');
                            builder.Append(language.LanguageCode).Append(" (").Append(value.Length)
                                .Append("): ").Append(value);
                        }
                        return builder.Length == 0
                            ? loc.Get("editor_font-cache_none")
                            : builder.ToString();
                    }
                    default: return loc.Get("editor_font-cache_unknown-string");
                }
            }
        }
    }
}
