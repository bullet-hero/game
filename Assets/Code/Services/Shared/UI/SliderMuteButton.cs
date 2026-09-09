using System;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Services.Shared.UI
{
    // A MUTE IS NOT A SECOND SETTING, and that is the whole design: there is no "muted" flag
    // anywhere in UserSettings, because a volume of 0 already IS silence and a stored bool beside it
    // is a second answer to one question - the pair can disagree, and the one that reaches the mixer
    // wins whatever the UI draws. So this button writes the slider, the slider writes the setting,
    // and "is it muted" is READ BACK from the value rather than remembered (the same discipline
    // CheckpointMath keeps for which checkpoint a run has reached).
    //
    // What IS remembered is the level to come back to, and only for the session: a mute captures the
    // slider's current value and an unmute puts it back, falling back to the slider's own high value
    // when there is nothing to restore (muted at load, or muted twice from zero). It is deliberately
    // not persisted - a player who left the game silent gets it back silent, which is what the
    // setting they saved says.
    //
    // It INSERTS ITSELF into the slider, after the label and before the track, because that gap is
    // the only place in the row that is empty at every width: the caption column is a fixed share
    // (--size-slider-label-width) and the words in it are short. A sibling in the row would land
    // left of the caption instead, which is the one position that pushes every label out of line.

    /// <summary> An icon button that mutes one <see cref="Slider"/> to its low value and restores
    /// the value it had. Owns no state the settings model can disagree with - "muted" is read off
    /// the slider. </summary>
    public sealed class SliderMuteButton : IDisposable
    {
        /// <summary> Added while the slider sits at its low value, so the stylesheet can swap the
        /// glyph. A modifier class rather than the `:checked` pseudo-state `.btn-icon1` already
        /// styles: checked paints the accent background that means "this mode is on", and a muted
        /// channel is a value, not a mode. </summary>
        public const string MutedClass = "settings-mute--muted";

        private readonly Slider _slider;
        private readonly Button _button;

        private float _restore;
        private bool _registered;

        public SliderMuteButton(Slider slider, params string[] classes)
        {
            _slider = slider;
            _restore = slider.highValue;

            _button = new Button { name = slider.name + "-mute" };
            foreach (var className in classes)
                _button.AddToClassList(className);

            // By the LABEL rather than by index: a BaseField builds its label element itself and a
            // hard 1 would land wherever a future release puts it.
            var index = _slider.hierarchy.IndexOf(_slider.labelElement) + 1;
            _slider.hierarchy.Insert(index, _button);
        }

        public Button Button => _button;

        public IDisposable Register()
        {
            if (_registered) return Disposable.Empty;
            _registered = true;

            _button.RegisterCallback<ClickEvent>(OnClicked);

            // The slider is written by Push() through the NOTIFYING setter, so a settings file
            // loaded or reset under the open screen moves the glyph with it and nothing has to be
            // pushed from outside.
            _slider.RegisterCallback<ChangeEvent<float>>(OnSliderChanged);

            Refresh();
            return Disposable.Create(Unregister);
        }

        public void Unregister()
        {
            if (!_registered) return;
            _registered = false;

            _button.UnregisterCallback<ClickEvent>(OnClicked);
            _slider.UnregisterCallback<ChangeEvent<float>>(OnSliderChanged);
        }

        public void Dispose()
        {
            Unregister();
            _button.RemoveFromHierarchy();
        }

        /// <summary> Whether the slider is at its low value, which is the only place the state is
        /// kept. </summary>
        public bool IsMuted => _slider.value <= _slider.lowValue;

        // PUBLIC BECAUSE THEY ARE THE TESTABLE HALF: UI Toolkit dispatches no event to an element
        // that is not on a panel, and an EditMode test has none - so a fixture reaches the decision
        // through these two and the callbacks below are one line each on top of them.

        /// <summary> Mutes to the slider's low value, or restores the level it was muted from -
        /// falling back to the slider's high value when there is nothing to come back to. </summary>
        public void Toggle()
        {
            if (IsMuted)
                _slider.value = _restore > _slider.lowValue ? _restore : _slider.highValue;
            else
            {
                _restore = _slider.value;
                _slider.value = _slider.lowValue;
            }

            Refresh();
        }

        /// <summary> Re-reads the slider and puts the glyph where it belongs. </summary>
        public void Refresh() => _button.EnableInClassList(MutedClass, IsMuted);

        private void OnClicked(ClickEvent evt) => Toggle();

        private void OnSliderChanged(ChangeEvent<float> evt) => Refresh();
    }
}
