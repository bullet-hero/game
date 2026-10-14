using BH.Services.Root.Services.Cloud;
using BH.Services.Shared.Cloud;
using BH.Shared.Localization;
using SimpleUITK;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Services.Root.ViewsUnmanaged
{
    // Settings -> Other, below profile transfer; ABSENT in a build without a cloud store. No switch and no
    // "Sync now": Steam's own per-game checkbox is the switch. Why: Docs/Architecture/CLOUD_SAVES.md

    /// <summary> The cloud saves row on the Settings screen's Other tab: whether saves follow the
    /// account, and when they last synced. </summary>
    public class CloudStatusView : View
    {
        private const string TitleKey = "settings_cloud_title";
        private const string OnKey = "settings_cloud_on";
        private const string DisabledKey = "settings_cloud_disabled";
        private const string UnavailableKey = "settings_cloud_unavailable";
        private const string LastSyncKey = "settings_cloud_last-sync";
        private const string NeverKey = "settings_cloud_never";

        private readonly ILocalizedText _text;
        private readonly CloudSyncService _cloud;

        private readonly Label _title;
        private readonly Label _state;
        private readonly Label _lastSync;

        private readonly CompositeDisposable _disposables = new(2);

        public CloudStatusView(ILocalizedText text, CloudSyncService cloud, VisualElement root) : base(root)
        {
            _text = text;
            _cloud = cloud;

            _title = Root.Q<Label>("cloud-status-title");
            _state = Root.Q<Label>("cloud-status-state");
            _lastSync = Root.Q<Label>("cloud-status-last-sync");
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();

            _text.LanguageChanged.Subscribe(_ => Refresh()).AddTo(_disposables);
            _cloud.Changed.Subscribe(_ => Refresh()).AddTo(_disposables);
            Refresh();
        }

        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _disposables.Dispose();
        }

        // Asked again on every opening: the player can untick Steam's checkbox while the game runs.
        protected override void ShowImpl()
        {
            base.ShowImpl();
            Refresh();
        }

        private void Refresh()
        {
            Root.style.display = _cloud.IsSupported ? DisplayStyle.Flex : DisplayStyle.None;
            if (!_cloud.IsSupported) return;

            _title.text = _text.Get(TitleKey);
            _state.text = _text.Get(_cloud.State switch
            {
                CloudStoreState.Available => OnKey,
                CloudStoreState.Disabled => DisabledKey,
                _ => UnavailableKey
            });

            var last = _cloud.LastSyncUtc;
            _lastSync.text = last.HasValue
                ? _text.Get(LastSyncKey, last.Value.ToLocalTime().ToString("g"))
                : _text.Get(NeverKey);
        }
    }
}
