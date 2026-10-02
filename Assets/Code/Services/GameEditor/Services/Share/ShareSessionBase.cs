using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using BH.SDK.Publishing;
using BH.Services.GameEditor.ViewsUnmanaged;
using BH.Shared.Localization;
using Cysharp.Threading.Tasks;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.Services.Share
{
    // What every destination's session draws the same way: labelled fields, the report under them, and a
    // check that may finish after the author has already switched to another destination. Every control
    // is built in code into the host the share view hands over, so a destination's layout is its own and
    // the view knows none of it.

    /// <summary> Shared skeleton of an <see cref="IShareSession"/>. </summary>
    public abstract class ShareSessionBase : IShareSession
    {
        private readonly Subject<Unit> _changed = new();
        private readonly CancellationTokenSource _lifetime = new();

        protected readonly VisualElement Host;
        protected readonly ILocalizedText Text;

        protected ShareSessionBase(VisualElement host, ILocalizedText text)
        {
            Host = host;
            Text = text;
        }

        public IObservable<Unit> Changed => _changed;

        public abstract bool CanRun { get; }

        /// <summary> Runs the destination. <paramref name="status"/> is the line beside the run button,
        /// for progress; <paramref name="outcome"/> sits under the button, for how the run ended. </summary>
        public abstract UniTask Run(Label status, VisualElement outcome, CancellationToken token);

        /// <summary> Cancelled when the session closes, so a check still running drops its answer. </summary>
        protected CancellationToken Lifetime => _lifetime.Token;

        protected bool IsClosed => _lifetime.IsCancellationRequested;

        protected void RaiseChanged()
        {
            if (!IsClosed) _changed.OnNext(Unit.Default);
        }

        public virtual void Dispose()
        {
            _lifetime.Cancel();
            _lifetime.Dispose();
            _changed.OnCompleted();
            _changed.Dispose();
            Host.Clear();
        }

        // ==================== Controls ====================

        protected Label Line(string value = null)
        {
            var label = new Label(value ?? string.Empty);
            label.AddToClassList("text1");
            label.AddToClassList("runtime-text");
            label.AddToClassList("share-line");
            Host.Add(label);
            return label;
        }

        // A dropdown is not a field1: that class styles a text input, and a popup under it draws with
        // Unity's own light default. dropdown2 is the label-width rung for labelled popups.
        protected DropdownField Dropdown(string labelKey, List<string> choices, int index)
        {
            var field = new DropdownField(Text.Get(labelKey), choices, Math.Max(0, Math.Min(index, choices.Count - 1)));
            field.AddToClassList("dropdown1");
            field.AddToClassList("dropdown2");
            Host.Add(field);
            return field;
        }

        // A MULTILINE FIELD TAKES ITS LABEL ON A LINE OF ITS OWN, the shape LevelMetadataView's
        // description and the marker inspector already use: field1 styles a one-line input, and a
        // labelled multiline under it stayed one line tall however long the text got.
        protected TextField Field(string labelKey, bool multiline = false, bool password = false)
        {
            if (!multiline)
            {
                var single = new TextField(Text.Get(labelKey)) { isPasswordField = password };
                single.AddToClassList("field1");
                Host.Add(single);
                return single;
            }

            var label = new Label(Text.Get(labelKey));
            label.AddToClassList("text1");
            label.AddToClassList("runtime-text");
            label.AddToClassList("share-multiline__label");
            Host.Add(label);

            var field = new TextField(string.Empty)
            {
                multiline = true,
                verticalScrollerVisibility = ScrollerVisibility.Auto,
            };
            field.AddToClassList("field-description1");
            field.AddToClassList("share-multiline");
            Host.Add(field);
            return field;
        }

        /// <summary> A foldout in the destination's own column, closed until the author opens it. </summary>
        protected Foldout Group(string titleKey)
        {
            var foldout = new Foldout { text = Text.Get(titleKey), value = false };
            foldout.AddToClassList("foldout1");
            foldout.AddToClassList("share-group");
            Host.Add(foldout);
            return foldout;
        }

        /// <summary> A toggle, into <paramref name="parent"/> or the destination's own column. </summary>
        protected Toggle Check(string labelKey, VisualElement parent = null)
        {
            var toggle = new Toggle(Text.Get(labelKey));
            toggle.AddToClassList("toggle1");
            toggle.AddToClassList("share-check");
            (parent ?? Host).Add(toggle);
            return toggle;
        }

        protected Button Button(string key, Action onClick)
        {
            var button = new Button(onClick) { text = Text.Get(key) };
            button.AddToClassList("btn1");
            Host.Add(button);
            return button;
        }

        /// <summary> Where the report goes, below every control added before it. </summary>
        protected VisualElement Report()
        {
            var report = new VisualElement();
            report.AddToClassList("share-report");
            Host.Add(report);
            return report;
        }

        protected void FillReport(VisualElement into, PublishReadinessReport report)
        {
            PublishReportRows.Fill(into, report, Text);
            for (var i = 0; i < into.childCount; i++)
                into[i].AddToClassList(i == 0 ? "share-report__summary" : "share-finding");
        }

        /// <summary> A name a save dialog can offer: the subject's own, minus what no file system accepts.
        /// Also what a recording is named after (<c>RecordingPaths</c>). </summary>
        protected internal static string FileNameOf(string name, string fallback)
        {
            var invalid = Path.GetInvalidFileNameChars();
            var clean = new string((name ?? string.Empty).Select(c => invalid.Contains(c) ? '_' : c).ToArray()).Trim();
            return string.IsNullOrEmpty(clean) ? fallback : clean;
        }
    }
}
