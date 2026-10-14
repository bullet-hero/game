using System;
using System.Globalization;
using BH.Services.Root.Services;
using BH.Services.Shared;
using BH.Services.Shared.Achievements;
using BH.Shared.Localization;
using SimpleUITK;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Services.Menu.Views
{
    // Reads AchievementsService and the icon set only - it opens no level and no statistics file. Rebuilt on
    // every Show, and while shown on every unlock or language change. A secret stays secret until it unlocks.

    /// <summary> The achievements of this build, grouped, with progress for the locked ones. </summary>
    public class AchievementsView : View
    {
        private readonly AchievementsService _achievements;
        private readonly AchievementIconSet _icons;
        private readonly ILocalizedText _text;
        private readonly KeybindingsService _keybindings;

        private readonly Button _back;
        private readonly Label _summary;
        private readonly ScrollView _list;

        private IDisposable _cancelDisposable;
        private readonly CompositeDisposable _shown = new();

        public AchievementsView(AchievementsService achievements, AchievementIconSet icons, ILocalizedText text,
            KeybindingsService keybindings, VisualElement root) : base(root)
        {
            _achievements = achievements;
            _icons = icons;
            _text = text;
            _keybindings = keybindings;

            _back = Root.Q<Button>("back");
            _summary = Root.Q<Label>("summary");
            _list = Root.Q<ScrollView>("list");
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            _back.RegisterCallback<ClickEvent>(Close);
        }

        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _back.UnregisterCallback<ClickEvent>(Close);
            _shown.Dispose();
        }

        protected override void ShowImpl()
        {
            base.ShowImpl();
            _cancelDisposable = _keybindings.SubscribeCancelWindow(Close);

            _achievements.Changed.Subscribe(_ => Rebuild()).AddTo(_shown);
            _text.LanguageChanged.Subscribe(_ => Rebuild()).AddTo(_shown);
            Rebuild();
        }

        protected override void HideImpl()
        {
            base.HideImpl();
            _cancelDisposable?.Dispose();
            _shown.Clear();
            _list.Clear();
        }

        private void Close() => Manager.Back();
        private void Close(ClickEvent e) => Manager.Back();

        private void Rebuild()
        {
            _list.Clear();

            var catalog = _achievements.Catalog;
            var unlocked = 0;
            foreach (var definition in catalog)
                if (_achievements.IsUnlocked(definition.Id))
                    unlocked++;

            _summary.text = _text.Get(AchievementKeys.Summary, unlocked, catalog.Count);

            foreach (var section in AchievementCatalogFilter.Sections(catalog))
            {
                var sectionUnlocked = 0;
                foreach (var definition in section.Entries)
                    if (_achievements.IsUnlocked(definition.Id))
                        sectionUnlocked++;

                _list.Add(AchievementRowFactory.CreateSectionHeader(_text.Get(AchievementKeys.Group(section.Group)),
                    _text.Get(AchievementKeys.GroupSummary, sectionUnlocked, section.Entries.Count)));

                foreach (var definition in section.Entries) _list.Add(CreateRow(definition));
            }
        }

        private VisualElement CreateRow(AchievementDefinition definition)
        {
            var unlockedUtc = _achievements.UnlockedUtc(definition.Id);
            if (unlockedUtc.HasValue)
            {
                _icons.TryGet(definition.Id, out var icon);
                var date = _text.Get(AchievementKeys.UnlockedOn, FormatDate(unlockedUtc.Value));
                return AchievementRowFactory.CreateRow(icon, _text.Get(definition.NameKey),
                    _text.Get(definition.DescriptionKey), false, null, null, date);
            }

            if (definition.Hidden)
                return AchievementRowFactory.CreateRow(_icons.Hidden, _text.Get(AchievementKeys.HiddenName),
                    _text.Get(AchievementKeys.HiddenDescription), true, null, null, null);

            _icons.TryGet(definition.Id, out var lockedIcon);
            var progress = _achievements.Progress(definition);
            return AchievementRowFactory.CreateRow(lockedIcon, _text.Get(definition.NameKey),
                _text.Get(definition.DescriptionKey), true, progress.Fraction,
                _text.Get(AchievementKeys.Progress, progress.Value, progress.Threshold), null);
        }

        private string FormatDate(DateTime utc)
        {
            CultureInfo culture;
            try
            {
                culture = CultureInfo.GetCultureInfo(_text.CurrentLanguage ?? "en");
            }
            catch (CultureNotFoundException)
            {
                culture = CultureInfo.InvariantCulture;
            }

            return utc.ToLocalTime().ToString("d", culture);
        }
    }
}
