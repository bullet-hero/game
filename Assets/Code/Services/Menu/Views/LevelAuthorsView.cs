using System;
using System.Collections.Generic;
using BH.Core.Services;
using BH.Core.Extensions;
using BH.SDK.Models.Meta;
using BH.SDK.Models.Values;
using BH.Services.Shared;
using BH.Shared.Localization;
using BH.Shared.Extensions;
using SimpleUITK;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace BH.Services.Menu.Views
{
    // The people who made the level itself - LevelMeta.LevelAuthors, mapping/design/timing. Kept
    // apart from the Licenses modal on purpose: that one is about licensed works and who owns them,
    // this one is about who built the thing being played. Merging them buries the level's own
    // authors under a wall of third-party pack credits.
    //
    // Every localized spelling of a name is shown, not just the one matching the current language:
    // a handle written differently per script is still the same person asking to be credited, and
    // this screen exists precisely to credit them.

    public class LevelAuthorsView : View
    {
        private readonly GameData _gameData;
        private readonly LocalizationService _localization;
        private readonly ILocalizedText _text;
        private readonly KeybindingsService _keybindings;

        private readonly ScrollView _list;
        private readonly Button _close;

        private IDisposable _backdrop;

        public LevelAuthorsView(GameData gameData, KeybindingsService keybindings,
            LocalizationService localization, ILocalizedText text, VisualElement root)
            : base(root, ManagedMode.View)
        {
            _localization = localization;
            _text = text;
            _gameData = gameData;
            _keybindings = keybindings;

            _list = Root.Q<ScrollView>("authors-list");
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
            if (_gameData.MetaInfo.IsNotValid()) return;

            var authors = _gameData.MetaInfo.Meta.LevelAuthors;
            if (authors == null || authors.Count == 0)
            {
                _list.Add(CreditRowFactory.CreateHeader(_text.Get("level_authors_none"), 20));
                return;
            }

            foreach (var author in authors)
            {
                if (author == null) continue;
                _list.Add(CreateAuthorRow(author));
            }
        }

        private VisualElement CreateAuthorRow(Author author)
        {
            var name = _localization.Resolve(author.Name);
            if (string.IsNullOrWhiteSpace(name)) name = _text.Get("level_authors_unnamed");

            // The credit leads the details line: what someone did is what a reader is looking for,
            // and the other spellings of their handle are a footnote to it.
            var details = GetLocalizedSpellings(author);
            var credit = _localization.Resolve(author.Credit);
            if (!string.IsNullOrWhiteSpace(credit)) details.Insert(0, credit);

            return CreditRowFactory.CreateRow(name, details, author.Url);
        }

        /// <summary> The other spellings of a localized name, minus the one already used as the row
        /// title; empty for a plain name. </summary>
        private List<string> GetLocalizedSpellings(Author author)
        {
            var spellings = new List<string>();
            if (author.Name is not StringLocalized localized) return spellings;

            var shown = _localization.Resolve(author.Name);
            foreach (var entry in localized.Strings)
            {
                if (string.IsNullOrWhiteSpace(entry.Value)) continue;
                if (entry.Value == shown) continue;
                spellings.Add(string.IsNullOrEmpty(entry.LanguageCode)
                    ? entry.Value
                    : $"{entry.LanguageCode}: {entry.Value}");
            }
            return spellings;
        }

        private void Close() => Hide();
        private void Close(ClickEvent e) => Hide();
    }
}
