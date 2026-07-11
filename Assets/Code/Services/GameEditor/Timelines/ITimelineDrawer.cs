using System;
using Unity.Mathematics;

namespace BH.Services.GameEditor.Timelines
{
    /// <summary>
    /// Отрисовщик одного слоя таймлайна. Владеет собственным пулом VisualElement'ов,
    /// которые ОДИН РАЗ добавляются в контейнеры BaseTimelineView (при создании в пуле)
    /// и далее переиспользуются через display:none/flex — это основа виртуализации.
    ///
    /// Контракт Draw: метод обязан быть идемпотентным — привести визуальное состояние слоя
    /// в соответствие переданному контексту, независимо от того, что было нарисовано ранее.
    /// Никаких инкрементальных предположений о прошлом состоянии.
    /// </summary>
    public interface ITimelineDrawer : IDisposable
    {
        /// <summary>
        /// Вызывается один раз при регистрации через BaseTimelineView.RegisterDrawer.
        /// Здесь создаётся и (опционально) прогревается пул элементов.
        /// </summary>
        void Initialize(BaseTimelineView view);

        /// <summary>
        /// Вызывается при любой инвалидации (скролл, зум, resize, изменение данных),
        /// но не чаще одного раза за кадр (коалесинг в BaseTimelineView.MarkDirty).
        /// </summary>
        void Draw(in TimelineDrawContext context);
    }

    /// <summary>
    /// Снимок состояния вьюпорта на момент перерисовки. Все значения — в ПИКСЕЛЯХ
    /// контента (уже с учётом масштаба). Конверсия в доменные единицы (кадры, лейны)
    /// — ответственность конкретного отрисовщика через его конфиг.
    /// </summary>
    public readonly struct TimelineDrawContext
    {
        /// <summary> Смещение вьюпорта = текущие значения скроллеров (px). </summary>
        public readonly float2 ViewportPosition;

        /// <summary> Видимый размер вьюпорта (px). </summary>
        public readonly float2 ViewportSize;

        /// <summary> Полный размер контента с учётом масштаба (SizeDelta * Scale, px). </summary>
        public readonly float2 ContentSize;

        /// <summary> Текущий масштаб таймлайна. </summary>
        public readonly float Scale;

        /// <summary> Правая/нижняя граница вьюпорта (px). </summary>
        public float2 ViewportMax => ViewportPosition + ViewportSize;

        public TimelineDrawContext(float2 viewportPosition, float2 viewportSize, float2 contentSize, float scale)
        {
            ViewportPosition = viewportPosition;
            ViewportSize = viewportSize;
            ContentSize = contentSize;
            Scale = scale;
        }
    }
}