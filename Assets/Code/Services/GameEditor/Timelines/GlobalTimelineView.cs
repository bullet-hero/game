using System.Collections.Generic;
using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.Timelines.Drawers;
using BH.Shared.Collections;
using Unity.Mathematics;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.Timelines
{
    public class GlobalTimelineView : BaseTimelineView
    {
        // ---- Тестовая конфигурация; позже приедет из твоих сервисов/настроек ----
        private const int TestFrameCount = 5000;   // всего кадров на таймлайне
        private const int TestLaneCount = 75;      // всего дорожек
        private const int TestItemCount = 2000;    // тестовых клипов
        private const float PixelsPerFrame = 20f;  // ширина кадра при Scale = 1
        private const float LaneHeight = 24f;      // высота дорожки при Scale = 1

        private readonly FrameTextDrawer _frameTextDrawer;
        private readonly TimelineItemsDrawer _itemsDrawer;

        // Тестовое хранилище Id -> данные. В бою это будет твой сервис —
        // TimelineItemsDrawer получает данные через делегат и о словаре не знает.
        private readonly Dictionary<int, TimelineItem> _testItems = new();

        public GlobalTimelineView(EditorSettings settings, VisualElement root) : base(root)
        {
            var frameTextConfig = new FrameTextDrawerConfig(settings.FrameText)
                { PixelsPerFrame = PixelsPerFrame };
            _frameTextDrawer = new FrameTextDrawer(frameTextConfig);

            var itemsConfig = TimelineItemsDrawerConfig.Default;
            itemsConfig.PixelsPerFrame = PixelsPerFrame;
            itemsConfig.LaneHeight = LaneHeight;
            _itemsDrawer = new TimelineItemsDrawer(itemsConfig, TryGetTestItem);
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();

            // Размер контента в пикселях выводится из доменной модели (кадры/лейны):
            SetSize(new float2(TestFrameCount * PixelsPerFrame, TestLaneCount * LaneHeight));

            // Порядок регистрации = порядок отрисовки слоёв (клипы поверх ничего, линейка отдельным контейнером)
            RegisterDrawer(_itemsDrawer);
            RegisterDrawer(_frameTextDrawer);

            FillTestData();
        }

        private void FillTestData()
        {
            var random = new System.Random(42); // фиксированный seed — воспроизводимая картинка

            for (var id = 0; id < TestItemCount; id++)
            {
                var lane = random.Next(0, TestLaneCount);
                var startFrame = random.Next(0, TestFrameCount - 60);
                var durationFrames = random.Next(4, 60);

                // Единицы — КАДРЫ и ЛЕЙНЫ (не пиксели!), см. соглашение в BaseTimelineView.TimelineTree API
                var item = new TimelineItem(id, startFrame, durationFrames, lane);

                _testItems.Add(id, item);
                AddTimelineItem(item);
            }
        }

        private bool TryGetTestItem(int id, out TimelineItem item) => _testItems.TryGetValue(id, out item);
    }
}