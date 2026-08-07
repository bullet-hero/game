using System;
using System.Collections.Generic;
using BH.Core.Extensions;
using BH.SDK.Models.Meta;
using BH.SDK.Models.Values;
using BH.Services.Shared;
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
        private readonly KeybindingsService _keybindings;

        private readonly ScrollView _list;
        private readonly Button _close;

        public LevelAuthorsView(GameData gameData, KeybindingsService keybindings, VisualElement root)
            : base(root, ManagedMode.View)
        {
            _gameData = gameData;
            _keybindings = keybindings;

            _list = Root.Q<ScrollView>("authors-list");
            _close = Root.Q<Button>("close");
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            _close.RegisterCallback<ClickEvent>(Close);
        }
        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _close.UnregisterCallback<ClickEvent>(Close);
        }

        private IDisposable _cancelDisposable;
        protected override void ShowImpl()
        {
            base.ShowImpl();
            _cancelDisposable = _keybindings.SubscribeCancel(Close);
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
                _list.Add(CreditRowFactory.CreateHeader("No authors credited", 20));
                return;
            }

            foreach (var author in authors)
            {
                if (author == null) continue;
                _list.Add(CreateAuthorRow(author));
            }
        }

        private static VisualElement CreateAuthorRow(Author author)
        {
            var name = author.Name.ToStringItem();
            if (string.IsNullOrWhiteSpace(name)) name = "Unnamed author";

            return CreditRowFactory.CreateRow(name, GetLocalizedSpellings(author), author.Url);
        }

        /// <summary> The other spellings of a localized name, minus the one already used as the row
        /// title; empty for a plain name. </summary>
        private static List<string> GetLocalizedSpellings(Author author)
        {
            var spellings = new List<string>();
            if (author.Name is not StringLocalized localized) return spellings;

            var shown = author.Name.ToStringItem();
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

        private void Close(InputAction.CallbackContext ctx) => Hide();
        private void Close(ClickEvent e) => Hide();
    }
}
