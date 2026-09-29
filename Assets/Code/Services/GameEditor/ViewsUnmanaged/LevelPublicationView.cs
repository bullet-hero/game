using BH.Services.GameEditor.Services.Share;
using BH.Services.Shared;
using BH.Core.Services;
using SimpleUITK;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.ViewsUnmanaged
{
    // THE LEVEL EDITOR'S PUBLICATION TAB: every way the open level leaves the device, through the one
    // share surface (ShareView). What used to live here - a profile dropdown, a Check button and a
    // Workshop form that was dead in every non-Steam build - is now the Steam destination's own controls,
    // and the archive and Afterbeat exports that sat on the Dangerous tab are destinations beside it.
    //
    // THE SUBJECT IS REOPENED ON EVERY SHOW, so each destination re-grades the level as it is now: the
    // level moves under this tab, and a run gated on a stale check is the one mistake the check exists
    // to prevent. Hiding closes it, dropping a check still in flight.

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
        // Docs/Plans/UI_PANEL_COST_PLAN.md sets the conditions.
        protected override bool DetachWhenHidden => true;

        protected override void HideImpl()
        {
            base.HideImpl();
            _share.Close();
        }
    }
}