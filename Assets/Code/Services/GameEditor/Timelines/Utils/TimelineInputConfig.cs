using System;

namespace BH.Services.GameEditor.Timelines.Utils
{
    /// <summary> Лимиты и чувствительность управления таймлайном колесом мыши (ctrl+wheel / shift+wheel). </summary>
    [Serializable]
    public struct TimelineInputConfig
    {
        /// <summary> Минимальный Scale. </summary>
        public float minScale;
        /// <summary> Максимальный Scale. </summary>
        public float maxScale;
        /// <summary> Мультипликативная чувствительность зума на единицу WheelEvent.delta.y (shift+wheel). </summary>
        public float zoomWheelSensitivity;
        /// <summary> Чувствительность горизонтального пана в px на единицу WheelEvent.delta.y (ctrl+wheel). </summary>
        public float panWheelSensitivity;

        public static TimelineInputConfig Default => new()
        {
            minScale = 0.1f,
            maxScale = 4f,
            zoomWheelSensitivity = 0.001f,
            panWheelSensitivity = 1f,
        };
    }
}