using System;
using System.Collections.Generic;
using BH.SDK.Models.Enums.Meta;
using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.Values;
using BH.Shared.Extensions;
using UniRx;
using UnityEngine.UIElements;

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
        private static readonly List<string> TypeChoices = new()
        {
            nameof(LicenseType.NoSpecified), nameof(LicenseType.Typical), nameof(LicenseType.Custom),
        };

        private readonly DropdownField _type;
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

        public LicenseValueView(VisualElement root)
        {
            _type = root.Q<DropdownField>("license-type");
            _typical = root.Q<DropdownField>("license-typical");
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

            _type.choices = new List<string>(TypeChoices);
            _typical.choices = new List<string>(Enum.GetNames(typeof(TypicalLicenseType)));

            _customName.isDelayed = true;
            _customUrl.isDelayed = true;
            _customText.isDelayed = true;

            _type.SubscribeCallbackValue(OnTypeChanged).AddTo(_disposables);
            _typical.SubscribeCallbackValue(_ => EmitCustomOrTypical()).AddTo(_disposables);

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
            _type.SetValueWithoutNotify(_currentType.ToString());
            UpdatePanels();

            switch (value)
            {
                case TypicalLicense typical:
                    _typical.SetValueWithoutNotify(typical.Type.ToString());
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

            var newType = (LicenseType)Enum.Parse(typeof(LicenseType), evt.newValue);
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

        private TypicalLicenseType ParseTypical()
            => Enum.TryParse<TypicalLicenseType>(_typical.value, out var parsed)
                ? parsed
                : TypicalLicenseType.CC_BY_NC_4_0;

        public void Dispose()
        {
            _disposables.Dispose();
            _valueChanged.Dispose();
        }
    }
}
