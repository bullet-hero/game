using System;
using BH.SDK;
using BH.Shared;
using BH.Shared.Extensions;
using UniRx;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.Shared.UI
{
    // A near-twin of GameEditor's AlignmentPresetsView, and deliberately not a reuse of it: that one
    // lives in the GameEditor assembly, which nothing under Services.Root references, and the four
    // "shape centroid" presets it carries mean nothing outside level content. What both share is the
    // convention, not the code - the 9 points come from BH.Shared.alignment either way, so a screen
    // built on this wrapper agrees with the editor about what 0,0 means.
    //
    // Emitting instead of writing: the wrapper owns no value. Whoever holds the setting decides what a
    // pick does with it, which is what lets the same grid drive a model field, a pair of numeric fields,
    // or both.

    /// <summary>
    /// A 3x3 alignment picker built out of nine already-authored buttons, found by a shared name
    /// prefix (<c>prefix-lt</c> … <c>prefix-rb</c>). Emits the picked point and highlights whichever
    /// cell matches the current value; it never stores one.
    /// </summary>
    public class AlignmentPresetGridWrapper : IDisposable
    {
        private static readonly string[] Suffixes =
        {
            "-lt", "-ct", "-rt",
            "-lm", "-cm", "-rm",
            "-lb", "-cb", "-rb",
        };

        private static readonly float2[] Presets =
        {
            alignment.left_top, alignment.center_top, alignment.right_top,
            alignment.left_middle, alignment.center_middle, alignment.right_middle,
            alignment.left_bottom, alignment.center_bottom, alignment.right_bottom,
        };

        private readonly Button[] _buttons = new Button[9];
        private readonly CompositeDisposable _disposables = new(9);
        private readonly Subject<float2> _picked = new();

        /// <summary> Fires whenever a cell is clicked, with that cell's fixed alignment. </summary>
        public IObservable<float2> Picked => _picked;

        /// <param name="root"> Element the nine buttons live under. </param>
        /// <param name="namePrefix"> Shared prefix of their element names. </param>
        public AlignmentPresetGridWrapper(VisualElement root, string namePrefix)
        {
            for (var i = 0; i < _buttons.Length; i++)
            {
                var button = root.Q<Button>(namePrefix + Suffixes[i]);
                if (button == null)
                    throw new ArgumentNullException(namePrefix + Suffixes[i]);

                var preset = Presets[i];
                _buttons[i] = button;
                _disposables.Add(button.SubscribeCallback<ClickEvent>(_ => OnClicked(preset)));
            }
        }

        /// <summary> Highlights whichever cell matches - call after every external change. Nothing
        /// matches a value between presets, which is the honest reading of a hand-tuned one. </summary>
        public void SetCurrent(float2 value)
        {
            for (var i = 0; i < _buttons.Length; i++)
                _buttons[i].SetCheckedPseudoState(ApproximatelyEqual(value, Presets[i]));
        }

        private void OnClicked(float2 preset)
        {
            SetCurrent(preset);
            _picked.OnNext(preset);
        }

        private static bool ApproximatelyEqual(float2 a, float2 b) =>
            Mathf.Approximately(a.x, b.x) && Mathf.Approximately(a.y, b.y);

        public void Dispose()
        {
            _disposables.Dispose();
            _picked.Dispose();
        }
    }
}
