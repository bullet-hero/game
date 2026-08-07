using System;
using System.Collections.Generic;
using BH.Core.Utils;
using BH.GameEditor;
using BH.GameEditor.Base;
using BH.GameEditor.Composites.Values;
using BH.GameEditor.Operations;
using BH.GameEditor.Services;
using BH.SDK.Models.Enum.Meta;
using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.Meta;
using BH.Services.GameEditor.Inspector.Contextual;
using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.Utils;
using BH.Services.Shared;
using BH.Shared.Extensions;
using SimpleUITK;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.ViewsUnmanaged
{
    // The level-wide half of metadata.json: identity (name/description), the terms it is published
    // under, what it contains, and who made it. Per-resource attribution is NOT here - a
    // ResourceMeta record is about exactly one resource, so it is edited from that resource's own
    // row on the Textures/Audios/Fonts tabs (see BaseLevelResourceView), where it cannot drift out
    // of step with the resources that actually exist.
    //
    // Every commit is one operation on the whole field/list (see OpMetaLevelAuthors' own comment on
    // why lists are replaced rather than patched), so one edit is one undo step.
    //
    // The level's own timeline shape (Level.Settings, level.json) is deliberately NOT here - it is
    // a different aggregate entirely and lives on the Core tab next to this one (LevelCoreView).

    public class LevelMetadataView : View
    {
        private readonly GameData _gameData;
        private readonly LevelEditor _levelEditor;
        private readonly OperationPool _operationPool;
        private readonly StringLocalizedEditorView _localizedEditor;

        private readonly StringValueView _levelName;
        private readonly StringValueView _levelDescription;
        private readonly LicenseValueView _levelLicense;
        private readonly AuthorsEditorView _levelAuthors;

        private readonly DropdownField _ageRating;
        private readonly VisualElement _descriptors;
        private readonly Dictionary<ContentDescriptor, Toggle> _descriptorToggles = new();

        private readonly CompositeDisposable _disposables;

        public LevelMetadataView(GameData gameData, LevelEditor levelEditor, OperationPool operationPool,
            StringLocalizedEditorView localizedEditor, EditorSettings editorSettings,
            VisualElement root) : base(root)
        {
            _gameData = gameData;
            _levelEditor = levelEditor;
            _operationPool = operationPool;
            _localizedEditor = localizedEditor;

            _levelName = new StringValueView(root.Q<VisualElement>("metadata-level-name-value"));
            _levelDescription = new StringValueView(root.Q<VisualElement>("metadata-level-description-value"));
            _levelLicense = new LicenseValueView(root.Q<VisualElement>("metadata-level-license"));
            _levelAuthors = new AuthorsEditorView(root.Q<VisualElement>("metadata-level-authors-list"),
                root.Q<Button>("metadata-level-authors-add"), editorSettings.AuthorItemTemplate,
                localizedEditor);

            _ageRating = root.Q<DropdownField>("metadata-level-age-rating");
            _descriptors = root.Q<VisualElement>("metadata-level-descriptors");
            _ageRating.choices = new List<string>(Enum.GetNames(typeof(AgeRating)));

            _disposables = new CompositeDisposable(16);
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();

            _levelName.ValueChanged.Subscribe(OnLevelNameChanged).AddTo(_disposables);
            _levelName.EditLocalizedRequested.Subscribe(NameRequested).AddTo(_disposables);
            _levelDescription.ValueChanged.Subscribe(OnLevelDescriptionChanged).AddTo(_disposables);
            _levelDescription.EditLocalizedRequested.Subscribe(DescriptionRequested).AddTo(_disposables);
            _levelLicense.ValueChanged.Subscribe(OnLevelLicenseChanged).AddTo(_disposables);
            _levelAuthors.Changed.Subscribe(OnLevelAuthorsChanged).AddTo(_disposables);
            _ageRating.SubscribeCallbackValue(OnAgeRatingChanged).AddTo(_disposables);

            BuildDescriptorToggles();

            _levelEditor.AnyApplied.Subscribe(AnyApplied).AddTo(_disposables);

            return;
            void NameRequested(Unit _) => OnEditLocalizedNameRequested();
            void DescriptionRequested(Unit _) => OnEditLocalizedDescriptionRequested();
            void AnyApplied(LevelEditorOperation _) => RefreshFields();
        }
        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _disposables.Dispose();
            _levelName.Dispose();
            _levelDescription.Dispose();
            _levelLicense.Dispose();
            _levelAuthors.Dispose();
        }
        protected override void ShowImpl()
        {
            base.ShowImpl();
            RefreshFields();
        }

        // Toggles are generated from the enum rather than spelled out in UXML, so a new descriptor
        // is one enum member and nothing else.
        private void BuildDescriptorToggles()
        {
            foreach (ContentDescriptor descriptor in Enum.GetValues(typeof(ContentDescriptor)))
            {
                if (descriptor == ContentDescriptor.None) continue;

                var toggle = new Toggle(LicensingDisplayUtils.GetDescriptorLabel(descriptor));
                toggle.AddToClassList("toggle1");
                _descriptors.Add(toggle);
                _descriptorToggles.Add(descriptor, toggle);

                toggle.SubscribeCallbackValue(_ => OnDescriptorsChanged()).AddTo(_disposables);
            }
        }

        private void RefreshFields()
        {
            if (!_gameData.ValidLevel) return;

            var meta = _gameData.MetaInfo.Meta;
            _levelName.Bind(meta.LevelName);
            _levelDescription.Bind(meta.LevelDescription);
            _levelLicense.Bind(meta.LevelLicense);
            _levelAuthors.Bind(meta.LevelAuthors);

            _ageRating.SetValueWithoutNotify(meta.LevelAgeRating.ToString());
            foreach (var (descriptor, toggle) in _descriptorToggles)
                toggle.SetValueWithoutNotify((meta.LevelContentDescriptors & descriptor) != 0);
        }

        private void OnLevelNameChanged(IString value)
        {
            var operation = _operationPool.Get<OpMetaLevelName>();
            operation.Init(value);
            _levelEditor.Execute(operation, _gameData);
        }
        private void OnLevelDescriptionChanged(IString value)
        {
            var operation = _operationPool.Get<OpMetaLevelDescription>();
            operation.Init(value);
            _levelEditor.Execute(operation, _gameData);
        }
        private void OnLevelLicenseChanged(ILicense value)
        {
            var operation = _operationPool.Get<OpMetaLevelLicense>();
            operation.Init(value);
            _levelEditor.Execute(operation, _gameData);
        }
        private void OnLevelAuthorsChanged(List<Author> value)
        {
            var operation = _operationPool.Get<OpMetaLevelAuthors>();
            operation.Init(value);
            _levelEditor.Execute(operation, _gameData);
        }
        private void OnAgeRatingChanged(ChangeEvent<string> evt)
        {
            if (!_gameData.ValidLevel) return;
            if (!Enum.TryParse<AgeRating>(_ageRating.value, out var rating)) return;

            var operation = _operationPool.Get<OpMetaLevelAgeRating>();
            operation.Init(rating);
            _levelEditor.Execute(operation, _gameData);
        }
        private void OnDescriptorsChanged()
        {
            if (!_gameData.ValidLevel) return;

            var descriptors = ContentDescriptor.None;
            foreach (var (descriptor, toggle) in _descriptorToggles)
            {
                if (toggle.value) descriptors |= descriptor;
            }

            var operation = _operationPool.Get<OpMetaLevelContentDescriptors>();
            operation.Init(descriptors);
            _levelEditor.Execute(operation, _gameData);
        }

        private void OnEditLocalizedNameRequested()
        {
            _localizedEditor.Open(_gameData.MetaInfo.Meta.LevelName, OnLevelNameChanged);
        }
        private void OnEditLocalizedDescriptionRequested()
        {
            _localizedEditor.Open(_gameData.MetaInfo.Meta.LevelDescription, OnLevelDescriptionChanged);
        }
    }
}
