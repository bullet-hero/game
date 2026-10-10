using BH.Core.Services;
using BH.Services.Shared.Build;
using BH.Shared.Extensions;
using BH.Shared.Localization;
using BH.Shared.Logging;
using SimpleUITK;
using UniRx;
using UnityEngine;
using UnityEngine.UIElements;
using VContainer.Unity;

namespace BH.Services.GameEditor.ViewsUnmanaged
{
    // The Editor Settings "Community" tab. Links come from BuildSpecService (no `#if` here); an empty url is
    // SKIPPED, not drawn dead. Visibility is EditorSettingsView's button group; rebuilds on a language change
    // (CommunityLinkAsset.UrlFor).

    /// <summary> Lists the project's community links and opens them. </summary>
    public class CommunityView : View, IInitializable
    {
        private readonly BuildSpecService _build;
        private readonly ILocalizedText _text;
        private readonly LocalizationService _localization;

        private readonly ScrollView _list;
        private readonly Label _placeholder;

        private readonly CompositeDisposable _rowDisposables = new(16);
        private readonly CompositeDisposable _disposables = new(2);

        public CommunityView(VisualElement root, BuildSpecService build, ILocalizedText text,
            LocalizationService localization)
            : base(root)
        {
            _build = build;
            _text = text;
            _localization = localization;

            _list = Root.Q<ScrollView>("community-list");
            _placeholder = Root.Q<Label>("community-placeholder");
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            _text.LanguageChanged.Subscribe(_ => Rebuild()).AddTo(_disposables);
            Rebuild();
        }

        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _rowDisposables.Dispose();
            _disposables.Dispose();
        }

        private void Rebuild()
        {
            _rowDisposables.Clear();
            _list.Clear();

            var shown = 0;
            foreach (var link in _build.CommunityLinks)
            {
                if (string.IsNullOrWhiteSpace(link.UrlFor(_localization.Current)))
                {
                    BHLogger.LogWarning<CommunityView>($"Community link '{link.Id}' has no url and is not shown.");
                    continue;
                }

                _list.Add(CreateCard(link));
                shown++;
            }

            // An empty tab has two causes that look identical - a channel with no links, and every
            // link missing its url - and both are worth saying out loud rather than showing a blank
            // panel that reads as a screen that failed to load.
            _placeholder.style.display = shown == 0 ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private VisualElement CreateCard(CommunityLinkAsset link)
        {
            var url = link.UrlFor(_localization.Current);

            var card = new Button();
            card.AddToClassList("btn1");
            card.AddToClassList("community-card");
            card.SubscribeCallback<ClickEvent>(_ => Application.OpenURL(url)).AddTo(_rowDisposables);

            if (link.Icon != null)
            {
                var icon = new Image { sprite = link.Icon, pickingMode = PickingMode.Ignore };
                icon.AddToClassList("community-card__icon");
                card.Add(icon);
            }

            var texts = new VisualElement { pickingMode = PickingMode.Ignore };
            texts.AddToClassList("community-card__texts");
            card.Add(texts);

            // The id is the fallback for a missing title, not the url: a row captioned with its own
            // address is unreadable, while `github-sdk` at least says which link lost its entry.
            var title = new Label(_text.GetOr(link.TitleKey, link.Id)) { pickingMode = PickingMode.Ignore };
            title.AddToClassList("text1");
            title.AddToClassList("community-card__title");
            texts.Add(title);

            if (_text.TryGet(link.DescriptionKey, out var description) && !string.IsNullOrEmpty(description))
            {
                var body = new Label(description) { pickingMode = PickingMode.Ignore };
                body.AddToClassList("text1");
                body.AddToClassList("community-card__description");
                texts.Add(body);
            }

            var address = new Label(url) { pickingMode = PickingMode.Ignore };
            address.AddToClassList("text1");
            address.AddToClassList("community-card__url");
            texts.Add(address);

            return card;
        }
    }
}