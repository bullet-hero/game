using System;
using BH.Core.Utils;
using BH.SDK.Models;
using BH.SDK.Models.Primitives;
using BH.Services.Root.Services;
using BH.Services.Shared;
using BH.Services.Shared.Avatars;
using BH.Services.Shared.Storage;
using BH.Services.Shared.ViewsUnmanaged;
using BH.Shared.Extensions;
using BH.Shared.Localization;
using Cysharp.Threading.Tasks;
using SimpleUITK;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Services.AvatarHub.Views
{
    // The player's skins: Classic first, then every file in skins/. The service owns the busy slot and the
    // IO; the hub's pending save is flushed before anything here changes which skin is worn.

    /// <summary> A modal listing the player's skins: wear, export, delete, import, duplicate. </summary>
    public class AvatarSkinsModalView : View
    {
        private const string TitleKey = "menu_avatar_tab-skins";
        private const string CloseKey = "menu_avatar_close";
        private const string CreateKey = "menu_avatar_create";
        private const string ImportKey = "menu_avatar_import";
        private const string DuplicateKey = "menu_avatar_duplicate";
        private const string OpenFolderKey = "menu_avatar_open-folder";
        private const string WearKey = "menu_avatar_wear";
        private const string WornKey = "menu_avatar_worn";
        private const string ExportKey = "menu_avatar_export";
        private const string DeleteKey = "menu_avatar_delete";
        private const string ClassicKey = "menu_avatar_classic";
        private const string NewerKey = "menu_avatar_newer";
        private const string ConfirmDeleteKey = "menu_avatar_confirm-delete";
        private const string ImportFailedKey = "menu_avatar_import-failed";
        private const string JsonExtension = "json";

        private readonly AvatarSkinService _skins;
        private readonly ILocalizedText _text;
        private readonly KeybindingsService _keybindings;
        private readonly FileSystemService _fileSystem;
        private readonly DangerousActionView _dangerousAction;

        private readonly Label _title;
        private readonly Label _status;
        private readonly Button _create;
        private readonly Button _import;
        private readonly Button _duplicate;
        private readonly Button _openFolder;
        private readonly Button _close;
        private readonly ScrollView _list;

        private readonly CompositeDisposable _shown = new();
        private IDisposable _backdrop;
        private IDisposable _cancelDisposable;
        private Action _flushSave;
        private readonly AvatarPreviewFace _face;
        private readonly System.Random _random = new();

        public AvatarSkinsModalView(AvatarSkinService skins, ILocalizedText text, KeybindingsService keybindings,
            FileSystemService fileSystem, DangerousActionView dangerousAction, AvatarSettings avatarSettings,
            VisualElement root) : base(root, ManagedMode.View)
        {
            _face = AvatarPreviewFace.From(avatarSettings);
            _skins = skins;
            _text = text;
            _keybindings = keybindings;
            _fileSystem = fileSystem;
            _dangerousAction = dangerousAction;

            _title = Root.Q<Label>("skins-title");
            _status = Root.Q<Label>("skins-status");
            _create = Root.Q<Button>("skins-create");
            _import = Root.Q<Button>("skins-import");
            _duplicate = Root.Q<Button>("skins-duplicate");
            _openFolder = Root.Q<Button>("skins-open-folder");
            _close = Root.Q<Button>("skins-close");
            _list = Root.Q<ScrollView>("skins-list");
        }

        /// <summary> Opens the list; <paramref name="flushSave"/> writes the hub's pending edit first. </summary>
        public void Open(Action flushSave)
        {
            _flushSave = flushSave;
            Show();
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            OnClick(_create, () => CreateAsync().Forget());
            OnClick(_import, () => ImportAsync().Forget());
            OnClick(_duplicate, () => DuplicateAsync().Forget());
            OnClick(_openFolder, OpenFolder);
            OnClick(_close, Hide);
            _backdrop = Root.Q("backdrop").SubscribeBackdropClose(Hide);
        }

        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _backdrop?.Dispose();
            _shown.Dispose();
        }

        protected override void ShowImpl()
        {
            base.ShowImpl();
            _cancelDisposable = _keybindings.SubscribeCancelWindow(Hide);
            _text.LanguageChanged.Subscribe(_ => ApplyTexts()).AddTo(_shown);
            _skins.Changed.Subscribe(_ => RefreshAsync().Forget()).AddTo(_shown);

            _openFolder.style.display = PathUtils.CanOpenFolder ? DisplayStyle.Flex : DisplayStyle.None;
            _import.SetEnabled(_fileSystem.CanPickFile);
            _status.text = string.Empty;
            ApplyTexts();
        }

        protected override void HideImpl()
        {
            base.HideImpl();
            _cancelDisposable?.Dispose();
            _shown.Clear();
        }

        // ClickEvent, not Button.clicked: a pad's submit reaches a button as a synthesised ClickEvent only.
        private static void OnClick(VisualElement element, Action action) =>
            element.RegisterCallback<ClickEvent>(_ => action());

        private void ApplyTexts()
        {
            _title.text = _text.Get(TitleKey);
            _create.text = _text.Get(CreateKey);
            _import.text = _text.Get(ImportKey);
            _duplicate.text = _text.Get(DuplicateKey);
            _openFolder.text = _text.Get(OpenFolderKey);
            _close.text = _text.Get(CloseKey);
            RefreshAsync().Forget();
        }

        private async UniTaskVoid RefreshAsync()
        {
            var entries = await _skins.ScanLibrary();
            _list.Clear();
            _list.Add(CreateRow(AvatarSkinId.Classic, null, _text.Get(ClassicKey), AvatarSkinBuiltins.Classic, null));
            foreach (var entry in entries)
                _list.Add(CreateRow(entry.Id, entry.Path, entry.DisplayName, entry.Model,
                    entry.IsNewer ? _text.Get(NewerKey) : entry.Error));
        }

        // A press on a wearable row wears it; a broken file can only be deleted, by its path - it may have
        // no usable id at all.
        private VisualElement CreateRow(AvatarSkinId id, string path, string title, AvatarSkin model, string error)
        {
            var worn = id == _skins.CurrentId;
            var row = new VisualElement();
            row.AddToClassList("avatar-hub-skin-row");
            row.EnableInClassList("avatar-hub-skin-row--worn", worn);
            row.EnableInClassList("avatar-hub-skin-row--broken", model == null);

            var thumb = new AvatarSkinPreviewElement { Skin = model, Face = _face };
            thumb.AddToClassList("avatar-hub-skin-thumb");
            row.Add(thumb);

            var text = new VisualElement();
            text.AddToClassList("avatar-hub-skin-text");
            var label = new Label(title);
            label.AddToClassList("text1");
            label.AddToClassList("avatar-hub-skin-title");
            text.Add(label);
            if (!string.IsNullOrEmpty(error))
            {
                var message = new Label(error);
                message.AddToClassList("text1");
                message.AddToClassList("avatar-hub-skin-error");
                text.Add(message);
            }

            row.Add(text);

            if (model == null)
            {
                row.Add(RowButton(DeleteKey, path != null, () => ConfirmDeleteFile(path, title)));
                return row;
            }

            if (!worn) OnClick(row, () => WearAsync(id).Forget());
            row.Add(RowButton(worn ? WornKey : WearKey, !worn, () => WearAsync(id).Forget()));
            if (id.IsBuiltin()) return row;

            row.Add(RowButton(ExportKey, _fileSystem.CanSaveFile, () => ExportAsync(id, title).Forget()));
            row.Add(RowButton(DeleteKey, !worn, () => ConfirmDelete(id, title)));
            return row;
        }

        private Button RowButton(string key, bool enabled, Action onClick)
        {
            var button = new Button { text = _text.Get(key) };
            // Stopped here, or the press would reach the row too and wear the skin it meant to export.
            button.RegisterCallback<ClickEvent>(e =>
            {
                e.StopPropagation();
                onClick();
            });
            button.AddToClassList("btn1");
            button.AddToClassList("avatar-hub-skin-btn");
            button.SetEnabled(enabled);
            return button;
        }

        private async UniTaskVoid WearAsync(AvatarSkinId id)
        {
            _flushSave?.Invoke();
            await _skins.Select(id);
        }

        private void ConfirmDeleteFile(string path, string title) =>
            _dangerousAction.Open(_text.Get(ConfirmDeleteKey, title), () => DeleteFileAsync(path).Forget());

        private async UniTaskVoid DeleteFileAsync(string path)
        {
            await _skins.DeleteFile(path);
            RefreshAsync().Forget();
        }

        // A new skin starts from chance - a random preset in random colours - rather than as a classic copy.
        private async UniTaskVoid CreateAsync()
        {
            _flushSave?.Invoke();
            var presets = await _skins.LoadPresets();
            await _skins.Create(AvatarSkinRandom.Make(presets, _random));
            RefreshAsync().Forget();
        }

        private void ConfirmDelete(AvatarSkinId id, string title) =>
            _dangerousAction.Open(_text.Get(ConfirmDeleteKey, title), () => DeleteAsync(id).Forget());

        private async UniTaskVoid DeleteAsync(AvatarSkinId id)
        {
            await _skins.Delete(id);
            RefreshAsync().Forget();
        }

        private async UniTaskVoid DuplicateAsync()
        {
            _flushSave?.Invoke();
            await _skins.Duplicate();
            RefreshAsync().Forget();
        }

        private async UniTaskVoid ImportAsync()
        {
            var picked = await _fileSystem.OpenFileAsync(_text.Get(ImportKey), JsonExtension);
            if (string.IsNullOrEmpty(picked)) return;

            var id = await _skins.Import(picked);
            _status.text = id == null ? _text.Get(ImportFailedKey) : string.Empty;
            RefreshAsync().Forget();
        }

        private async UniTaskVoid ExportAsync(AvatarSkinId id, string title)
        {
            var picked = await _fileSystem.SaveFileAsync(_text.Get(ExportKey), title, JsonExtension);
            if (string.IsNullOrEmpty(picked)) return;
            await _skins.Export(id, picked);
        }

        private void OpenFolder()
        {
            System.IO.Directory.CreateDirectory(_skins.Root);
            PathUtils.OpenFolder(_skins.Root);
        }
    }
}
