using System.Collections.Generic;
using BH.Services.Shared.Storage;
using BH.Services.Shared.ViewsUnmanaged;
using BH.Shared.Extensions;
using BH.Shared.Localization;
using SimpleUITK;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Services.Root.ViewsUnmanaged
{
    // Settings -> Other; the second half of explicit permission (StorageConsentView explains the ask). Asked
    // of the system EVERY time, never cached (getPersistedUriPermissions is the only truth). The whole panel
    // is ABSENT without native storage. REVOKING goes through DangerousActionView; granting does not.

    /// <summary> The folder-access rows on the Settings screen's Other tab. </summary>
    public class StorageAccessView : View
    {
        private const string TitleKey = "settings_other_storage-title";
        private const string HintKey = "settings_other_storage-hint";
        private const string EmptyKey = "settings_other_storage-empty";
        private const string RevokeKey = "settings_other_storage-revoke";
        private const string ConfirmRevokeKey = "settings_other_storage-confirm-revoke";

        private readonly ILocalizedText _text;
        private readonly DangerousActionView _dangerousAction;

        private readonly Label _title;
        private readonly Label _hint;
        private readonly Label _empty;
        private readonly VisualElement _list;

        private readonly List<VisualElement> _rows = new();
        private readonly CompositeDisposable _disposables = new(2);

        public StorageAccessView(ILocalizedText text, DangerousActionView dangerousAction,
            VisualElement root) : base(root)
        {
            _text = text;
            _dangerousAction = dangerousAction;

            _title = Root.Q<Label>("storage-access-title");
            _hint = Root.Q<Label>("storage-access-hint");
            _empty = Root.Q<Label>("storage-access-empty");
            _list = Root.Q<VisualElement>("storage-access-list");
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();

            _text.LanguageChanged.Subscribe(_ => Refresh()).AddTo(_disposables);
            Refresh();
        }

        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _disposables.Dispose();
        }

        // Re-asked on every opening rather than pushed by anything: a grant can be taken from
        // outside the game entirely, so what was true when the screen was last closed says nothing.
        protected override void ShowImpl()
        {
            base.ShowImpl();
            Refresh();
        }

        private void Refresh()
        {
            var native = NativeStorageProvider.Available;
            Root.style.display = new StyleEnum<DisplayStyle>(
                native == null ? DisplayStyle.None : DisplayStyle.Flex);

            if (native == null) return;

            _title.text = _text.Get(TitleKey);
            _hint.text = _text.Get(HintKey);
            _empty.text = _text.Get(EmptyKey);

            var grants = native.ListGrants();
            _empty.style.display = new StyleEnum<DisplayStyle>(
                grants.Count == 0 ? DisplayStyle.Flex : DisplayStyle.None);

            Rebuild(grants);
        }

        // Rows are rebuilt rather than pooled: there are at most a handful of grants and the list is
        // touched twice a session. A `ListView` here would be machinery for nothing.
        private void Rebuild(IReadOnlyList<NativeStorageGrant> grants)
        {
            foreach (var row in _rows) row.RemoveFromHierarchy();
            _rows.Clear();

            var revoke = _text.Get(RevokeKey);
            foreach (var grant in grants)
            {
                var row = new VisualElement { style = { flexDirection = FlexDirection.Row } };
                row.style.alignItems = Align.Center;
                row.style.marginTop = 4;

                var name = new Label(grant.Name);
                name.AddToClassList("text1");
                name.style.flexGrow = 1;
                name.style.flexShrink = 1;
                name.style.whiteSpace = WhiteSpace.Normal;

                var button = new Button { text = revoke };
                button.AddToClassList("btn-dangerous1");
                button.style.width = Length.Percent(25);

                // The grant is captured, not read back off the row: the list is rebuilt on confirm,
                // so by the time the callback runs this row no longer exists.
                var captured = grant;
                button.clicked += () => AskRevoke(captured);

                row.Add(name);
                row.Add(button);
                _list.Add(row);
                _rows.Add(row);
            }
        }

        private void AskRevoke(NativeStorageGrant grant)
        {
            // string.Format rather than the table's own substitution: an entry created by a CSV
            // import carries IsSmart = false, so its {0} would reach the screen as literal braces.
            var message = _text.Get(ConfirmRevokeKey, grant.Name);
            _dangerousAction.Open(message, () =>
            {
                NativeStorageProvider.Available?.ReleaseGrant(grant.Location);
                Refresh();
            });
        }
    }
}