using BH.Services.GameEditor.Services.Share;
using BH.Services.Shared;
using BH.Core.Services;
using SimpleUITK;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.ViewsUnmanaged
{
    // The Publication tab: every way the open level leaves the device, through the one ShareView. The subject
    // is reopened on EVERY show so each destination re-grades the level as it is now (a stale check is the
    // mistake it prevents); hiding closes it, dropping a check in flight.

    /// <summary> The Level Settings Publication tab: share the open level. </summary>
    public sealed class LevelPublicationView : View
    {
        private readonly GameData _gameData;
        private readonly LocalizationService _localization;
        private readonly ShareView _share;

        public LevelPublicationView(GameData gameData, LocalizationService localization, ShareViewFactory share,
            VisualElement root) : base(root)
        {
            _gameData = gameData;
            _localization = localization;

            var body = new ScrollView(ScrollViewMode.Vertical);
            body.AddToClassList("scrollview1");
            body.AddToClassList("share-scroll");
            Root.Add(body);

            _share = share.Create(body);
        }

        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _share.Dispose();
        }

        protected override void ShowImpl()
        {
            base.ShowImpl();
            if (!_gameData.ValidLevel) return;
            _share.Open(ShareSubject.Level(_localization.Resolve(_gameData.MetaInfo.Meta.LevelName)));
        }

        // A tab: ButtonMaskGroupWrapper hides it whenever another one is picked, so it leaves the
        // panel while unselected, and anything it schedules waits for the next show.
        // Docs/Plans/UI_PANEL_COST_PLAN_COMPLETED.md sets the conditions.
        protected override bool DetachWhenHidden => true;

        protected override void HideImpl()
        {
            base.HideImpl();
            _share.Close();
        }
    }
}