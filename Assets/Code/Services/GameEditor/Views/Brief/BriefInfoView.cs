using System;
using System.Text;
using BH.Shared.Localization;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.Views.Brief
{
    // The renderer half of the brief line, and the only thing here that touches the table. It holds
    // the LINE rather than the resolved string, so a language change re-renders what is already on
    // screen without the owning view rebinding anything - the same bargain LocalizedBinder makes,
    // except that a brief line is several keys chosen per selection and LocalizedBinder binds one.
    //
    // The status is a SECOND LABEL, not rich text inside the first: its colour is a `--color-*`
    // token, and a `<color=...>` tag cannot read one. A second label also lets the status wrap onto
    // its own line, which is what makes room for a sentence rather than a word.

    /// <summary> Draws a <see cref="BriefLine"/> into an inspector tab's header row. </summary>
    public sealed class BriefInfoView : IDisposable
    {
        private const string Separator = " · ";
        private const string WarningClass = "warning1";
        private const string ErrorClass = "error1";

        private readonly ILocalizedText _text;
        private readonly Label _info;
        private readonly Label _status;
        private readonly StringBuilder _builder = new(64);
        private readonly IDisposable _languageSubscription;

        private BriefLine _line;

        /// <param name="root">Anything above both labels - a tab root is what every caller passes.</param>
        public BriefInfoView(VisualElement root, ILocalizedText text)
        {
            _text = text;
            _info = root.Q<Label>("brief-info");
            _status = root.Q<Label>("brief-status");

            _languageSubscription = text.LanguageChanged.Subscribe(_ => Render());
            Clear();
        }

        /// <summary> Shows <paramref name="line"/>, resolving every key in it against the table. </summary>
        public void Set(BriefLine line)
        {
            _line = line;
            Render();
        }

        /// <summary> Blanks the line - what an unbound tab shows. </summary>
        public void Clear() => Set(BriefLine.Empty);

        public void Dispose() => _languageSubscription?.Dispose();

        private void Render()
        {
            if (_info == null) return;

            _builder.Clear();
            if (!_line.IsEmpty)
            {
                for (var i = 0; i < _line.Parts.Count; i++)
                {
                    if (i > 0) _builder.Append(Separator);
                    _builder.Append(Resolve(_line.Parts[i]));
                }
            }
            _info.text = _builder.ToString();

            RenderStatus();
        }

        private string Resolve(BriefPart part)
        {
            if (part.IsLiteral) return part.Text ?? string.Empty;
            return part.Args == null || part.Args.Length == 0
                ? _text.Get(part.Key)
                : _text.Get(part.Key, part.Args);
        }

        private void RenderStatus()
        {
            if (_status == null) return;

            var status = _line.Status;
            _status.EnableInClassList(WarningClass, status.Severity == BriefSeverity.Warning);
            _status.EnableInClassList(ErrorClass, status.Severity == BriefSeverity.Error);

            if (!status.HasValue)
            {
                _status.text = string.Empty;
                _status.style.display = DisplayStyle.None;
                return;
            }

            _status.text = status.Args == null || status.Args.Length == 0
                ? _text.Get(status.Key)
                : _text.Get(status.Key, status.Args);
            _status.style.display = DisplayStyle.Flex;
        }
    }
}
