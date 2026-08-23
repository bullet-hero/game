using System;
using System.Collections.Generic;
using BH.SDK.Models.Enums.Meta;
using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.Values;
using BH.Shared.Extensions;
using UniRx;
using UnityEngine;
using UnityEngine.UIElements;
using BH.Shared.Localization;

namespace BH.GameEditor.Composites.Values
{
    /// <summary>
    /// IValueView&lt;ILicense&gt; - NoSpecified (no fields) / Typical (one preset dropdown) / Custom
    /// (name+url+text plus the seven permission flags). Same shape and the same Operation-agnostic
    /// contract as StringValueView, and like it, queries pre-existing named elements off whatever
    /// root it is given rather than owning a template - so the level's own license block and the
    /// per-resource one can be the same code against two pieces of markup.
    /// </summary>
    public class LicenseValueView : IValueView<ILicense>
    {
        // The variants this field OFFERS, in the order the dropdown lists them - the
        // wrapper indexes this array, so it is what the value is read back out of.
        private static readonly LicenseType[] TypeValues =
        {
            LicenseType.NoSpecified, LicenseType.Typical, LicenseType.Custom,
        };

        private readonly DropdownField _type;
        private readonly LocalizedEnumDropdown<LicenseType> _typeChoices;
        private readonly LocalizedEnumDropdown<TypicalLicenseType> _typicalChoices;
        private readonly Button _typicalOpen;
        private readonly LicenseInfoSettings _licenseInfo;
        private readonly DropdownField _typical;
        private readonly VisualElement _customPanel;
        private readonly TextField _customName;
        private readonly TextField _customUrl;
        private readonly TextField _customText;
        private readonly Toggle _aggressive;
        private readonly Toggle _allowsDistribution;
        private readonly Toggle _allowsModification;
        private readonly Toggle _allowsCommercial;
        private readonly Toggle _requiresAttribution;
        private readonly Toggle _requiresDisclosure;
        private readonly Toggle _requiresSame;

        private readonly CompositeDisposable _disposables = new(16);
        private readonly Subject<ILicense> _valueChanged = new();
        public IObservable<ILicense> ValueChanged => _valueChanged;

        private LicenseType _currentType;

        public bool IsBind { get; private set; }

        public LicenseValueView(VisualElement root, ILocalizedText text, LicenseInfoSettings licenseInfo)
        {
            _licenseInfo = licenseInfo;
            _type = root.Q<DropdownField>("license-type");
            _typical = root.Q<DropdownField>("license-typical");
            _typicalOpen = root.Q<Button>("license-typical-open");
            _customPanel = root.Q<VisualElement>("license-custom-panel");
            _customName = root.Q<TextField>("license-custom-name");
            _customUrl = root.Q<TextField>("license-custom-url");
            _customText = root.Q<TextField>("license-custom-text");
            _aggressive = root.Q<Toggle>("license-custom-aggressive");
            _allowsDistribution = root.Q<Toggle>("license-custom-allows-distribution");
            _allowsModification = root.Q<Toggle>("license-custom-allows-modification");
            _allowsCommercial = root.Q<Toggle>("license-custom-allows-commercial");
            _requiresAttribution = root.Q<Toggle>("license-custom-requires-attribution");
            _requiresDisclosure = root.Q<Toggle>("license-custom-requires-disclosure");
            _requiresSame = root.Q<Toggle>("license-custom-requires-same");

            _typeChoices = new LocalizedEnumDropdown<LicenseType>(_type, text, TypeValues);
            // Every shipped license, named the way the world writes it ("CC BY-NC 4.0") rather
            // than the way C# spells the member ("CC_BY_NC_4_0"). English needs that as much as
            // Russian does, which is why this one is not on the technical-identifier list.
            _typicalChoices = new LocalizedEnumDropdown<TypicalLicenseType>(_typical, text);

            _customName.isDelayed = true;
            _customUrl.isDelayed = true;
            _customText.isDelayed = true;

            _typeChoices.Register().AddTo(_disposables);
            _type.SubscribeCallbackValue(OnTypeChanged).AddTo(_disposables);
            _typicalChoices.Register().AddTo(_disposables);
            _typical.SubscribeCallbackValue(_ => { RefreshTypicalOpen(); EmitCustomOrTypical(); })
                .AddTo(_disposables);
            _typicalOpen.SubscribeCallback<ClickEvent>(OnOpenLicenseClicked).AddTo(_disposables);

            _customName.SubscribeCallbackValue(_ => EmitCustomOrTypical()).AddTo(_disposables);
            _customUrl.SubscribeCallbackValue(_ => EmitCustomOrTypical()).AddTo(_disposables);
            _customText.SubscribeCallbackValue(_ => EmitCustomOrTypical()).AddTo(_disposables);
            _aggressive.SubscribeCallbackValue(_ => EmitCustomOrTypical()).AddTo(_disposables);
            _allowsDistribution.SubscribeCallbackValue(_ => EmitCustomOrTypical()).AddTo(_disposables);
            _allowsModification.SubscribeCallbackValue(_ => EmitCustomOrTypical()).AddTo(_disposables);
            _allowsCommercial.SubscribeCallbackValue(_ => EmitCustomOrTypical()).AddTo(_disposables);
            _requiresAttribution.SubscribeCallbackValue(_ => EmitCustomOrTypical()).AddTo(_disposables);
            _requiresDisclosure.SubscribeCallbackValue(_ => EmitCustomOrTypical()).AddTo(_disposables);
            _requiresSame.SubscribeCallbackValue(_ => EmitCustomOrTypical()).AddTo(_disposables);
        }

        public void Bind(ILicense value)
        {
            IsBind = true;
            Refresh(value);
        }
        public void Unbind() => IsBind = false;

        private void Refresh(ILicense value)
        {
            _currentType = value?.GetModelType() ?? LicenseType.NoSpecified;
            _typeChoices.SetValueWithoutNotify(_currentType);
            UpdatePanels();

            switch (value)
            {
                case TypicalLicense typical:
                    _typicalChoices.SetValueWithoutNotify(typical.Type);
                    RefreshTypicalOpen();
                    break;
                case CustomLicense custom:
                    _customName.SetValueWithoutNotify(custom.LicenseName);
                    _customUrl.SetValueWithoutNotify(custom.LicenseUrl);
                    _customText.SetValueWithoutNotify(custom.LicenseText);
                    _aggressive.SetValueWithoutNotify(custom.Aggressive);
                    _allowsDistribution.SetValueWithoutNotify(custom.AllowsDistribution);
                    _allowsModification.SetValueWithoutNotify(custom.AllowsModification);
                    _allowsCommercial.SetValueWithoutNotify(custom.AllowsCommercialUse);
                    _requiresAttribution.SetValueWithoutNotify(custom.RequiresAttribution);
                    _requiresDisclosure.SetValueWithoutNotify(custom.RequiresSourceDisclosure);
                    _requiresSame.SetValueWithoutNotify(custom.RequiresSameLicense);
                    break;
            }
        }

        private void UpdatePanels()
        {
            _typical.style.display = _currentType == LicenseType.Typical ? DisplayStyle.Flex : DisplayStyle.None;
            _customPanel.style.display = _currentType == LicenseType.Custom ? DisplayStyle.Flex : DisplayStyle.None;
        }

        // Switching the variant keeps whatever the other panels already hold, exactly like the rest
        // of the Composites family - an author flipping Typical -> Custom -> Typical to compare
        // wordings should find their text still there.
        private void OnTypeChanged(ChangeEvent<string> evt)
        {
            if (!IsBind) return;

            var newType = _typeChoices.Value.Value;
            if (newType == _currentType) return;
            if (newType == _currentType) return;

            _currentType = newType;
            UpdatePanels();
            Emit();
        }

        private void EmitCustomOrTypical()
        {
            if (!IsBind) return;
            Emit();
        }

        private void Emit() => _valueChanged.OnNext(Build());

        private ILicense Build() => _currentType switch
        {
            LicenseType.Typical => new TypicalLicense(ParseTypical()),
            LicenseType.Custom => new CustomLicense(_customName.value ?? string.Empty,
                _customUrl.value ?? string.Empty, _customText.value ?? string.Empty,
                _aggressive.value, _allowsDistribution.value, _allowsModification.value,
                _allowsCommercial.value, _requiresAttribution.value, _requiresDisclosure.value,
                _requiresSame.value),
            _ => new NoSpecifiedLicense(),
        };

        // By INDEX, like every other localized dropdown here: the text is one-way, so a
        // translated choice cannot be parsed back.
        private TypicalLicenseType ParseTypical() => _typicalChoices.Value.Value;

        // DISABLED RATHER THAN HIDDEN, and that is the whole point of the button: `Proprietary`
        // is the one licence with no public text, so a control that quietly vanished would read
        // as the editor having lost it rather than as the licence having none to read.
        private void RefreshTypicalOpen()
        {
            var known = _licenseInfo != null && _licenseInfo.TryGetUrl(ParseTypical(), out _);
            _typicalOpen.SetEnabled(known);
        }

        // Application.OpenURL rather than anything of this project's own: the address is not a
        // file the game owns, and every platform this ships to answers this call by handing the
        // link to whatever the player reads the web with.
        private void OnOpenLicenseClicked(ClickEvent evt)
        {
            if (_licenseInfo == null) return;
            if (!_licenseInfo.TryGetUrl(ParseTypical(), out var url)) return;

            Application.OpenURL(url);
        }

        public void Dispose()
        {
            _disposables.Dispose();
            _typeChoices.Dispose();
            _typicalChoices.Dispose();
            _valueChanged.Dispose();
        }
    }
}
