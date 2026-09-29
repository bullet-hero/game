using System;
using System.Linq;
using System.Threading;
using BH.SDK.Publishing;
using BH.Services.GameEditor.ViewsUnmanaged;
using BH.Services.Shared;
using BH.Services.Root.Services;
using BH.Services.Shared.Progress;
using BH.Services.Shared.Steam;
using BH.Shared.Localization;
using Cysharp.Threading.Tasks;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.Services.Share
{
    // THE STEAM WORKSHOP, present only where the Steam seam is installed (a Steam build with the client
    // running). ALWAYS GRADED AGAINST THE STANDARD PROFILE - the Workshop's own rules. The author used to
    // pick a profile from a dropdown, and grading a Workshop upload against anything else answered a
    // question the Workshop does not ask.
    //
    // A collection is offered only while it is the player's own: an upload of somebody else's Workshop
    // item is refused by the Steam side anyway, and an archive is how one is passed on. One holding media
    // alone (textures, fonts, audio) is offered but refused with a line saying why: media goes up only as
    // what a prefab, theme, shape or effect of the same collection uses.

    /// <summary> Publishes the open level or one of the player's collections to the Workshop. </summary>
    public sealed class SteamWorkshopShareDestination : IShareDestination
    {
        private static readonly PublishProfile Profile = PublishProfile.CreateStandard();

        private readonly GameData _gameData;
        private readonly WorkshopPublishService _publish;
        private readonly ILocalizedText _text;
        private readonly UserLogger _logger;

        public SteamWorkshopShareDestination(GameData gameData, WorkshopPublishService publish, ILocalizedText text,
            UserLogger logger)
        {
            _gameData = gameData;
            _publish = publish;
            _text = text;
            _logger = logger;
        }

        public string Id => "steam-workshop";
        public string NameKey => "editor_share_steam";
        public string DescriptionKey => "editor_share_steam-description";
        public string RunKey => "editor_publish_publish";

        public bool IsAvailable => _publish.IsAvailable;

        public bool Supports(ShareSubject subject) => subject.Kind switch
        {
            ShareSubjectKind.Level => true,
            ShareSubjectKind.Collection => subject.Collection is { IsWritable: true, Content: not null },
            _ => false,
        };

        public IShareSession Open(ShareSubject subject, VisualElement host) => new Session(this, subject, host);

        private sealed class Session : ShareSessionBase
        {
            private readonly SteamWorkshopShareDestination _owner;
            private readonly ShareSubject _subject;
            private readonly DropdownField _visibility;
            private readonly TextField _changeLog;
            private readonly Label _refusal;
            private readonly VisualElement _report;
            private PublishReadinessReport _last;
            private bool _graded;

            public Session(SteamWorkshopShareDestination owner, ShareSubject subject, VisualElement host)
                : base(host, owner._text)
            {
                _owner = owner;
                _subject = subject;

                _visibility = Dropdown("editor_publish_visibility", PublishReportRows.VisibilityNames(Text),
                    (int)WorkshopVisibility.Private);
                _changeLog = Field("editor_publish_changelog", multiline: true);

                Tags("editor_share_tags", subject.Kind == ShareSubjectKind.Level
                    ? new[] { "level" }
                    : new[] { "collection" }.Concat(WorkshopPublishService.ContentKindsOf(subject.Collection.Content)));

                _refusal = Line();
                _report = Report();
                Grade().Forget();
            }

            private bool Protected => _subject.Kind == ShareSubjectKind.Level && _owner._gameData.MetaInfo.LevelProtected;

            private bool MediaOnly => _subject.Kind == ShareSubjectKind.Collection
                                      && !WorkshopPublishService.CarriesOwnContent(_subject.Collection.Content);

            public override bool CanRun => _graded && !_last.HasErrors && !Protected && !MediaOnly
                                           && (_subject.Kind != ShareSubjectKind.Level || _owner._gameData.ValidLevel);

            private async UniTaskVoid Grade()
            {
                if (Protected) _refusal.text = Text.Get("editor_publish_protected");
                else if (MediaOnly) _refusal.text = Text.Get("editor_share_steam-media-only");
                _refusal.style.display = Protected || MediaOnly ? DisplayStyle.Flex : DisplayStyle.None;

                PublishReadinessReport report;
                if (_subject.Kind == ShareSubjectKind.Level)
                {
                    if (!_owner._gameData.ValidLevel) return;
                    report = _owner._publish.AnalyzeLevel(Profile);
                }
                else
                {
                    report = await _owner._publish.AnalyzeCollection(_subject.Collection, Profile, Lifetime);
                    if (IsClosed) return;
                }

                _last = report;
                _graded = true;
                FillReport(_report, _last);
                RaiseChanged();
            }

            public override async UniTask Run(Label status, CancellationToken token)
            {
                if (!CanRun)
                {
                    status.text = Text.Get("editor_publish_blocked");
                    return;
                }

                var visibility = (WorkshopVisibility)Math.Max(0, _visibility.index);
                var progress = new Progress<float>(value =>
                    status.text = Text.Get("editor_publish_progress", (int)(value * 100)));

                var result = _subject.Kind == ShareSubjectKind.Level
                    ? await _owner._publish.PublishLevel(visibility, _changeLog.value, progress, token)
                    : await _owner._publish.PublishCollection(_subject.Collection, visibility, _changeLog.value,
                        progress, token);

                PublishReportRows.ShowResult(status, result, Text, _owner._logger);
                if (result.Success && result.NeedsAgreement) _owner._publish.OpenItemPage(result.FileId);
            }
        }
    }
}
