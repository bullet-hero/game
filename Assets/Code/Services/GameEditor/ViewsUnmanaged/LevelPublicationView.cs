using System;
using System.Linq;
using BH.SDK.Publishing;
using BH.Services.GameEditor.Services;
using BH.Services.Root.Services;
using BH.Services.Shared;
using BH.Services.Shared.Progress;
using BH.Services.Shared.Steam;
using BH.Services.Shared.UI;
using BH.Shared.Localization;
using Cysharp.Threading.Tasks;
using SimpleUITK;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.ViewsUnmanaged
{
    // THE LEVEL EDITOR'S PUBLICATION TAB. Grading is offered in every build - a readiness report says
    // what a stranger would be missing whether or not this build can upload - and the upload itself
    // only where the Steam seam is installed; elsewhere the tab says so and points at the archive
    // export, which is how a level leaves a phone.
    //
    // THE REPORT IS RE-GRADED ON EVERY SHOW AND BEFORE EVERY PUBLISH, never cached across edits: the
    // level moves under this tab, and a publish gated on a stale report is the one mistake the gate
    // exists to prevent. Errors block; warnings and advice are shown and left to the author.
    //
    // THE PUBLISH BUTTON IS A BusyButtonView with an availability predicate, per this assembly's rule:
    // the slot is held for the whole upload, and greying is an affordance on top of it.

    /// <summary> The Level Settings Publication tab: grade the open level, and publish it to the Workshop. </summary>
    public sealed class LevelPublicationView : View
    {
        private readonly GameData _gameData;
        private readonly WorkshopPublishService _publish;
        private readonly BusyGateService _busy;
        private readonly ILocalizedText _text;
        private readonly UserLogger _logger;

        private readonly DropdownField _profile;
        private readonly DropdownField _visibility;
        private readonly TextField _changeLog;
        private readonly Label _tags;
        private readonly Label _status;
        private readonly Button _check;
        private readonly Button _publishButton;
        private readonly Label _unavailable;
        private readonly VisualElement _report;
        private readonly BusyButtonView _publishBusy;

        private readonly CompositeDisposable _disposables = new(4);

        private PublishReadinessReport _last;
        private bool _hasReport;

        public LevelPublicationView(GameData gameData, WorkshopPublishService publish, BusyGateService busy,
            ILocalizedText text, UserLogger logger, VisualElement root) : base(root)
        {
            _gameData = gameData;
            _publish = publish;
            _busy = busy;
            _text = text;
            _logger = logger;

            var body = new ScrollView(ScrollViewMode.Vertical);
            body.AddToClassList("scrollview1");
            body.style.flexGrow = 1;
            Root.Add(body);

            _profile = new DropdownField();
            _profile.RegisterValueChangedCallback(_ => Grade());
            AddField(body, _profile);

            _visibility = new DropdownField();
            AddField(body, _visibility);

            _changeLog = new TextField { multiline = true };
            AddField(body, _changeLog);

            _tags = Line(body);
            _unavailable = Line(body);

            var buttons = new VisualElement();
            buttons.style.flexDirection = FlexDirection.Row;
            buttons.style.flexWrap = Wrap.Wrap;
            body.Add(buttons);

            _check = new Button(Grade);
            _check.AddToClassList("btn1");
            buttons.Add(_check);

            _publishButton = new Button(() => Publish().Forget());
            _publishButton.AddToClassList("btn1");
            buttons.Add(_publishButton);

            _status = Line(body);
            _report = new VisualElement();
            body.Add(_report);

            _publishBusy = new BusyButtonView(busy, _publishButton, CanPublish);
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            _publishBusy.Register().AddTo(_disposables);
            _text.LanguageChanged.Subscribe(_ => Relabel()).AddTo(_disposables);
            Relabel();
        }

        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _disposables.Dispose();
        }

        protected override void ShowImpl()
        {
            base.ShowImpl();
            _status.text = string.Empty;
            Grade();
        }

        private void Relabel()
        {
            var profiles = WorkshopPublishService.Profiles;
            _profile.label = _text.Get("editor_publish_profile");
            _profile.choices = profiles.Select(p => PublishReportRows.ProfileName(p, _text)).ToList();
            if (_profile.index < 0) _profile.SetValueWithoutNotify(_profile.choices[0]);

            _visibility.label = _text.Get("editor_publish_visibility");
            _visibility.choices = PublishReportRows.VisibilityNames(_text);
            if (_visibility.index < 0) _visibility.SetValueWithoutNotify(_visibility.choices[(int)WorkshopVisibility.Private]);

            _changeLog.label = _text.Get("editor_publish_changelog");
            _tags.text = _text.Get("editor_publish_tags", "level");
            _check.text = _text.Get("editor_publish_check");
            _publishButton.text = _text.Get("editor_publish_publish");

            _unavailable.text = _publish.IsAvailable ? string.Empty : _text.Get("editor_publish_unavailable");
            _unavailable.style.display = _publish.IsAvailable ? DisplayStyle.None : DisplayStyle.Flex;
            _visibility.style.display = _publish.IsAvailable ? DisplayStyle.Flex : DisplayStyle.None;
            _changeLog.style.display = _publish.IsAvailable ? DisplayStyle.Flex : DisplayStyle.None;
            _publishButton.style.display = _publish.IsAvailable ? DisplayStyle.Flex : DisplayStyle.None;

            if (_hasReport) PublishReportRows.Fill(_report, _last, _text);
        }

        private PublishProfile Profile => WorkshopPublishService.Profiles[Math.Max(0, _profile.index)];

        private bool CanPublish() => _publish.IsAvailable && _hasReport && !_last.HasErrors
                                     && !_gameData.MetaInfo.LevelProtected;

        private void Grade()
        {
            if (_gameData.Level == null) return;

            _last = _publish.AnalyzeLevel(Profile);
            _hasReport = true;
            PublishReportRows.Fill(_report, _last, _text);
            if (_gameData.MetaInfo.LevelProtected) _status.text = _text.Get("editor_publish_protected");
            _publishBusy.Refresh();
        }

        private async UniTaskVoid Publish()
        {
            Grade();
            if (!CanPublish())
            {
                _status.text = _text.Get("editor_publish_blocked");
                return;
            }

            if (!_busy.TryEnter(out var slot)) return;
            WorkshopPublishResult result;
            using (slot)
            {
                var progress = new Progress<float>(value => _status.text = _text.Get("editor_publish_progress", (int)(value * 100)));
                result = await _publish.PublishLevel((WorkshopVisibility)Math.Max(0, _visibility.index), _changeLog.value, progress);
            }

            PublishReportRows.ShowResult(_status, result, _text, _logger);
            if (result.Success && result.NeedsAgreement) _publish.OpenItemPage(result.FileId);
        }

        private static void AddField(VisualElement parent, VisualElement field)
        {
            field.AddToClassList("field1");
            parent.Add(field);
        }

        private static Label Line(VisualElement parent)
        {
            var label = new Label();
            label.AddToClassList("text1");
            label.AddToClassList("runtime-text");
            label.style.whiteSpace = WhiteSpace.Normal;
            parent.Add(label);
            return label;
        }
    }
}
