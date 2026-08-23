using BH.Services.GameEditor.Models;
using BH.Services.Root.ViewsUnmanaged;
using BH.Shared.Extensions;
using BH.Shared.Localization;
using SimpleUITK;
using UniRx;
using UnityEngine.UIElements;
using VContainer.Unity;

namespace BH.Services.GameEditor.ViewsUnmanaged
{
    // The Editor Settings "Guidelines" tab: the author's guide, as a table of contents whose rows
    // open the same window a `?` opens. Which articles exist and in which order is GuideCatalog's
    // decision and NOT this view's, and the argument for writing that list by hand rather than
    // deriving it from the table is recorded there.
    //
    // A row is a title plus a one-line summary, which is what separates this list from the hint
    // index it replaced: a title alone ("Frames and time") tells an author nothing about whether the
    // next four minutes are worth spending, and thirty of them read as a menu rather than as a book.
    //
    // It does NOT own its own visibility: EditorSettingsView's button group shows and hides
    // `guidelines-view` by name, the same way it does every other tab on that screen. So this view
    // never calls Show/Hide - it only fills the element.
    //
    // Rebuilt on a language change rather than on a settings change: every string in here is text
    // resolved once into a Label, so the language is the only thing that can invalidate it.

    /// <summary> Lists the author's guide and opens its articles. </summary>
    public class GuidelinesView : View, IInitializable
    {
        private readonly HintWindowView _window;
        private readonly ILocalizedText _text;

        private readonly ScrollView _list;
        private readonly Label _placeholder;

        private readonly CompositeDisposable _rowDisposables = new(32);
        private readonly CompositeDisposable _disposables = new(2);

        public GuidelinesView(VisualElement root, HintWindowView window, ILocalizedText text)
            : base(root)
        {
            _window = window;
            _text = text;

            _list = Root.Q<ScrollView>("guidelines-list");
            _placeholder = Root.Q<Label>("guidelines-placeholder");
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

            var resolved = 0;
            foreach (var section in GuideCatalog.Sections)
            {
                var heading = new Label(_text.Get(section.TitleKey)) { pickingMode = PickingMode.Ignore };
                heading.AddToClassList("text1");
                heading.AddToClassList("guidelines-area");
                _list.Add(heading);

                foreach (var article in section.Articles)
                {
                    if (_text.TryGet(article.HeaderKey, out _)) resolved++;
                    _list.Add(CreateRow(article));
                }
            }

            // Nothing resolving means the string table did not load, which on this screen is worth
            // saying out loud: the catalog is never empty, so an empty-looking list here has exactly
            // one cause and it is not "no articles yet".
            _placeholder.style.display = resolved == 0 ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private VisualElement CreateRow(GuideArticle article)
        {
            var key = article.Key;

            var row = new Button();
            row.AddToClassList("btn1");
            row.AddToClassList("guidelines-row");
            row.SubscribeCallback<ClickEvent>(_ => _window.Open(key)).AddTo(_rowDisposables);

            // The key is the fallback rather than an empty caption, for the same reason the hint
            // window prints a missing key instead of opening blank: a row nobody can name is a row
            // nobody can report.
            var title = new Label(_text.Get(article.HeaderKey)) { pickingMode = PickingMode.Ignore };
            title.AddToClassList("text1");
            title.AddToClassList("guidelines-row__title");
            row.Add(title);

            if (_text.TryGet(article.SummaryKey, out var summary) && !string.IsNullOrEmpty(summary))
            {
                var body = new Label(summary) { pickingMode = PickingMode.Ignore };
                body.AddToClassList("text1");
                body.AddToClassList("guidelines-row__summary");
                row.Add(body);
            }

            return row;
        }
    }
}
