using System.Threading;
using BH.SDK.Interop;
using BH.SDK.Interop.AfterBeat;
using BH.Services.GameEditor.Utils;
using BH.Services.GameEditor.ViewsUnmanaged;
using BH.Services.Shared;
using BH.Services.Root.Services;
using BH.Services.Shared.Progress;
using BH.Shared.Localization;
using Cysharp.Threading.Tasks;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.Services.Share
{
    // THE LEVEL AS AN AFTERBEAT FOLDER. Desktop only in any build, Steam or not: ABFolderService writes
    // with System.IO, which a picked Android location does not support (see its own header).
    //
    // ITS CHECK IS THE CONVERSION ITSELF, run in memory: ABInterop.ExportLevel writes nothing, so the
    // author reads what Afterbeat cannot carry BEFORE choosing a folder rather than after, and the run
    // converts again from the level as it is then.

    /// <summary> Sends the open level to Afterbeat as a level folder. </summary>
    public sealed class AfterbeatShareDestination : IShareDestination
    {
        private const string ReportName = "Afterbeat export";

        private readonly GameData _gameData;
        private readonly ABFolderService _folders;
        private readonly InteropReportView _interopReport;
        private readonly ILocalizedText _text;
        private readonly UserLogger _logger;

        public AfterbeatShareDestination(GameData gameData, ABFolderService folders, InteropReportView interopReport,
            ILocalizedText text, UserLogger logger)
        {
            _gameData = gameData;
            _folders = folders;
            _interopReport = interopReport;
            _text = text;
            _logger = logger;
        }

        public string Id => "afterbeat";
        public string NameKey => "editor_share_afterbeat";
        public string DescriptionKey => "editor_share_afterbeat-description";
        public string RunKey => "editor_share_export";

        public bool IsAvailable => _folders.IsSupported;

        public bool Supports(ShareSubject subject) => subject.Kind == ShareSubjectKind.Level;

        public IShareSession Open(ShareSubject subject, VisualElement host) => new Session(this, host);

        private sealed class Session : ShareSessionBase
        {
            private readonly AfterbeatShareDestination _owner;
            private readonly bool _convertible;

            public Session(AfterbeatShareDestination owner, VisualElement host) : base(host, owner._text)
            {
                _owner = owner;
                Line(Text.Get("editor_share_afterbeat-note"));

                var gameData = owner._gameData;
                if (!gameData.ValidLevel) return;

                var exported = ABInterop.ExportLevel(gameData.Level, gameData.MetaInfo.Meta);
                _convertible = !string.IsNullOrEmpty(exported.LevelJson);

                if (!_convertible)
                {
                    Line(Text.Get("editor_share_afterbeat-failed")).AddToClassList("rule-row--error");
                    return;
                }

                var report = exported.Report;
                if (report == null || report.IsClean)
                {
                    Line(Text.Get("editor_share_afterbeat-clean"));
                    return;
                }

                // The summary stays English on purpose: it is the interop report's own line, read in bug
                // reports (LOCALIZATION_HISTORY section 6).
                Line(InteropTextService.Summary(report, ReportName)).AddToClassList("rule-row--warning");
                Button("editor_share_afterbeat-details", () => owner._interopReport.Open(report, ReportName));
            }

            public override bool CanRun => _convertible && _owner._gameData.ValidLevel;

            public override async UniTask Run(Label status, VisualElement result, CancellationToken token)
            {
                if (!CanRun) return;

                var gameData = _owner._gameData;
                var outcome = await _owner._folders.PickAndWriteAsync(gameData.Level, gameData.MetaInfo.Meta);
                if (!outcome.Written)
                {
                    status.text = Text.Get("editor_afterbeat_export-cancelled");
                    return;
                }

                status.text = outcome.Folder;
                _owner._logger.InfoKey("editor_afterbeat_exported", outcome.Folder);

                var report = outcome.Report;
                if (report == null || report.IsClean)
                {
                    _owner._logger.InfoKey("editor_afterbeat_lossless");
                    return;
                }

                _owner._logger.Warn(InteropTextService.Summary(report, ReportName) + " " +
                                    Text.Get("editor_export_song-not-copied"));
                _owner._interopReport.Open(report, ReportName);
            }
        }
    }
}
