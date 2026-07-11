using System.Collections.Generic;
using BH.Shared.Collections;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.Timelines.Drawers
{
    public struct TimelineItemsDrawerConfig
    {
        /// <summary> Ширина одного кадра в пикселях при Scale = 1. </summary>
        public float PixelsPerFrame;
        /// <summary> Высота одной дорожки в пикселях при Scale = 1. </summary>
        public float LaneHeight;
        /// <summary> Запас за границами вьюпорта в px. </summary>
        public float OverscanPx;
        /// <summary> Предсоздание пула. </summary>
        public int WarmupCount;

        public static TimelineItemsDrawerConfig Default => new()
        {
            PixelsPerFrame = 20f,
            LaneHeight = 24f,
            OverscanPx = 200f,
            WarmupCount = 64,
        };
    }

    /// <summary>
    /// Референсный отрисовщик элементов таймлайна (клипов) поверх TimelineSegmentTree.
    /// Демонстрирует полный цикл виртуализации:
    ///   пиксельный вьюпорт -> вьюпорт в кадрах/лейнах -> QueryTimeline -> diff по Id -> пул.
    ///
    /// Данные (Id -> TimelineItem) приходят снаружи через делегат ItemProvider —
    /// в тесте это словарь GlobalTimelineView, в бою подставишь свой сервис.
    ///
    /// ВАЖНО (соглашение): дерево хранит элементы в КАДРАХ и ЛЕЙНАХ
    /// (StartX = кадр, Width = длительность в кадрах), зум — только множитель
    /// при конверсии в пиксели, индекс при зуме не перестраивается.
    /// </summary>
    public sealed class TimelineItemsDrawer : ITimelineDrawer
    {
        public delegate bool ItemProvider(int id, out TimelineItem item);

        private readonly TimelineItemsDrawerConfig _config;
        private readonly ItemProvider _provider;

        private BaseTimelineView _view;
        private TimelineElementPool<VisualElement> _pool;
        private NativeList<int> _queryResults;

        private readonly Dictionary<int, VisualElement> _active = new(); // Id -> живой элемент
        private readonly HashSet<int> _visible = new();
        private readonly List<int> _releaseBuffer = new();

        private float _lastFrameWidth = -1f; // width/height трогаем только при смене масштаба

        public TimelineItemsDrawer(TimelineItemsDrawerConfig config, ItemProvider provider)
        {
            _config = config;
            _provider = provider;
        }

        public void Initialize(BaseTimelineView view)
        {
            _view = view;
            _pool = new TimelineElementPool<VisualElement>(CreateElement, _config.WarmupCount);
            _queryResults = new NativeList<int>(256, Allocator.Persistent);
        }

        public void Draw(in TimelineDrawContext context)
        {
            var frameWidth = _config.PixelsPerFrame * context.Scale;
            var laneHeight = _config.LaneHeight * context.Scale;
            if (frameWidth < 1e-3f || laneHeight < 1e-3f) return;

            // 1) пиксельный вьюпорт -> вьюпорт в единицах дерева (кадры / лейны)
            var startFrame = (context.ViewportPosition.x - _config.OverscanPx) / frameWidth;
            var widthFrames = (context.ViewportSize.x + _config.OverscanPx * 2f) / frameWidth;
            var startLane = (int)math.floor((context.ViewportPosition.y - _config.OverscanPx) / laneHeight);
            var laneCount = (int)math.ceil((context.ViewportSize.y + _config.OverscanPx * 2f) / laneHeight) + 1;

            _view.QueryTimeline(new TimelineViewport(startFrame, startLane, widthFrames, laneCount), _queryResults);

            var scaleChanged = !Mathf.Approximately(frameWidth, _lastFrameWidth);
            _lastFrameWidth = frameWidth;

            // 2) множество видимых Id
            _visible.Clear();
            for (var i = 0; i < _queryResults.Length; i++)
                _visible.Add(_queryResults[i]);

            // 3) ушедшее из вьюпорта -> в пул
            _releaseBuffer.Clear();
            foreach (var kv in _active)
                if (!_visible.Contains(kv.Key))
                    _releaseBuffer.Add(kv.Key);
            foreach (var id in _releaseBuffer)
            {
                _pool.Release(_active[id]);
                _active.Remove(id);
            }

            // 4) аренда недостающего + позиционирование всего видимого
            foreach (var id in _visible)
            {
                if (!_provider(id, out var item)) continue; // Id есть в индексе, но данных нет — пропускаем

                var isNew = !_active.TryGetValue(id, out var element);
                if (isNew)
                {
                    element = _pool.Rent();
                    _active.Add(id, element);
                }

                // Позиция — каждый Draw, это дёшево (transform, layout не трогается)
                element.style.translate = new Translate(item.StartX * frameWidth, item.Lane * laneHeight);

                // width/height ИНВАЛИДИРУЮТ layout — трогаем только при новой аренде или зуме.
                // NB: если данные элемента мутируют (клип растянули), diff по Id этого не заметит —
                // при мутации данных нужно либо снять кэш (сбросить _lastFrameWidth), либо
                // прокидывать признак "данные грязные" и обновлять размер безусловно.
                if (isNew || scaleChanged)
                {
                    element.style.width = item.Width * frameWidth;
                    element.style.height = laneHeight;
                }
            }
        }

        public void Dispose()
        {
            _active.Clear();
            if (_queryResults.IsCreated)
                _queryResults.Dispose();
        }

        private VisualElement CreateElement()
        {
            var element = new VisualElement
            {
                pickingMode = PickingMode.Ignore,          // на этапе теста не мешаем drag'у; для интерактивных клипов включишь Position
                usageHints = UsageHints.DynamicTransform,
            };

            // тестовый внешний вид — в бою замени на USS-класс
            element.style.backgroundColor = new Color(0.3f, 0.55f, 0.9f, 0.85f);
            element.style.borderTopLeftRadius = 3f;
            element.style.borderTopRightRadius = 3f;
            element.style.borderBottomLeftRadius = 3f;
            element.style.borderBottomRightRadius = 3f;

            _view.AddContent(element, float2.zero); // один раз в иерархию, дальше только translate
            return element;
        }
    }
}