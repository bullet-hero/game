using System.Collections.Generic;
using BH.Shared.Collections;
using Unity.Mathematics;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.Timelines.Drawers
{
    public struct FrameTextDrawerConfig
    {
        /// <summary> Опциональный UXML-шаблон; ожидается Label внутри. null = обычный new Label(). </summary>
        public VisualTreeAsset Template;
        /// <summary> Ширина одного кадра в пикселях при Scale = 1. </summary>
        public float PixelsPerFrame;
        /// <summary> Минимальное расстояние между подписями в px — от него считается адаптивный шаг. </summary>
        public float MinLabelSpacingPx;
        /// <summary> Запас за границами вьюпорта, чтобы подписи не "рождались" ровно на краю экрана. </summary>
        public float OverscanPx;
        /// <summary> Сколько Label'ов предсоздать в пул при инициализации. </summary>
        public int WarmupCount;

        public FrameTextDrawerConfig(VisualTreeAsset template)
        {
            Template = template;
            PixelsPerFrame = 20f;
            MinLabelSpacingPx = 60f;
            OverscanPx = 200f;
            WarmupCount = 32;
        }
        public FrameTextDrawerConfig(VisualTreeAsset template, float pixelsPerFrame,
            float minLabelSpacingPx, float overscanPx, int warmupCount)
        {
            Template = template;
            PixelsPerFrame = pixelsPerFrame;
            MinLabelSpacingPx = minLabelSpacingPx;
            OverscanPx = overscanPx;
            WarmupCount = warmupCount;
        }
    }

    /// <summary>
    /// Рисует подписи номеров кадров на горизонтальной линейке (containerHorizontal).
    ///
    /// Виртуализация: живут только Label'ы в пределах вьюпорта (+ overscan), остальные
    /// скрыты в пуле. Шаг подписей адаптивный — 1/2/5 × 10^k — так что при любом зуме
    /// подписи не наезжают друг на друга, а видимых Label'ов всегда всего
    /// ~ViewportWidth / MinLabelSpacingPx (пара десятков), независимо от длины таймлайна.
    /// </summary>
    public sealed class FrameTextDrawer : ITimelineDrawer
    {
        private FrameTextDrawerConfig _config;

        private BaseTimelineView _view;
        private TimelineElementPool<Label> _pool;

        private readonly Dictionary<int, Label> _active = new();     // кадр -> живой Label
        private readonly HashSet<int> _needed = new();               // кадры, нужные в текущем Draw
        private readonly List<int> _releaseBuffer = new();           // нельзя мутировать _active внутри foreach по нему
        private readonly Dictionary<int, string> _textCache = new(); // int.ToString() кэш — ноль аллокаций при скролле туда-сюда

        public FrameTextDrawer(FrameTextDrawerConfig config)
        {
            _config = config;
        }
        public FrameTextDrawer(VisualTreeAsset template)
        {
            _config = new FrameTextDrawerConfig(template);
        }

        public void Initialize(BaseTimelineView view)
        {
            _view = view;
            _pool = new TimelineElementPool<Label>(CreateLabel, _config.WarmupCount);
        }

        public void Draw(in TimelineDrawContext context)
        {
            var frameWidth = _config.PixelsPerFrame * context.Scale;
            if (frameWidth < 1e-3f) return; // защита от вырожденного масштаба

            // адаптивный шаг: минимальное число кадров между подписями -> ближайшее "красивое"
            var step = SelectStep(_config.MinLabelSpacingPx / frameWidth);

            var first = (int)math.floor((context.ViewportPosition.x - _config.OverscanPx) / frameWidth);
            var last = (int)math.ceil((context.ViewportMax.x + _config.OverscanPx) / frameWidth);
            var maxFrame = (int)math.round(context.ContentSize.x / frameWidth);

            first = math.max(first, 0);
            first -= first % step; // прилипаем к сетке шага, чтобы подписи не "прыгали" при скролле
            last = math.min(last, maxFrame);

            _needed.Clear();
            for (var frame = first; frame <= last; frame += step)
                _needed.Add(frame);

            // 1) в пул — всё, что вышло из вьюпорта или не попало в новую сетку шага (зум)
            _releaseBuffer.Clear();
            foreach (var kv in _active)
                if (!_needed.Contains(kv.Key))
                    _releaseBuffer.Add(kv.Key);
            foreach (var frame in _releaseBuffer)
            {
                _pool.Release(_active[frame]);
                _active.Remove(frame);
            }

            // 2) арендуем недостающее, позиционируем всё нужное
            foreach (var frame in _needed)
            {
                if (!_active.TryGetValue(frame, out var label))
                {
                    label = _pool.Rent();
                    label.text = GetFrameText(frame);
                    _active.Add(frame, label);
                }

                // translate, а не left: не инвалидирует layout, меняется только transform
                label.style.translate = new Translate(frame * frameWidth, 0f);
            }
        }

        public void Dispose()
        {
            // сами элементы живут в иерархии view и умрут вместе с ней
            _active.Clear();
            _textCache.Clear();
        }

        // "Красивые" шаги: 1, 2, 5, 10, 20, 50, 100, 200, 500 ...
        private static int SelectStep(float minFrames)
        {
            var pow = 1;
            while (pow < int.MaxValue / 10)
            {
                if (pow >= minFrames) return pow;
                if (pow * 2 >= minFrames) return pow * 2;
                if (pow * 5 >= minFrames) return pow * 5;
                pow *= 10;
            }
            return pow;
        }

        private string GetFrameText(int frame)
        {
            if (!_textCache.TryGetValue(frame, out var text))
            {
                text = frame.ToString();
                _textCache.Add(frame, text);
            }
            return text;
        }

        private Label CreateLabel()
        {
            Label label = null;
            if (_config.Template != null)
                label = _config.Template.Instantiate().Q<Label>(); // Add в контейнер ниже перепривяжет родителя
            label ??= new Label();

            label.pickingMode = PickingMode.Ignore;         // не перехватываем PointerDown/Move у ScrollView (иначе сломается драг)
            label.usageHints = UsageHints.DynamicTransform; // подсказка рендереру: элемент часто двигается через transform

            // В иерархию — РОВНО ОДИН РАЗ, на позицию 0. Дальше только style.translate.
            _view.AddContentHorizontal(label, 0f);
            return label;
        }
    }
}