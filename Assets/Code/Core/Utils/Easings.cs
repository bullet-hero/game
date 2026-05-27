using BH.SDK.Models.Enum;
using BH.Shared.Utils;
using Unity.Mathematics;
using UnityEngine;

namespace BH.Core.Utils
{
    public static class Easings
    {
        private const float C1 = 1.70158f;
        private const float C2 = C1 * 1.525f;
        private const float C3 = C1 + 1f;
        private const float C4 = 2 * math.PI / 3f;
        private const float C5 = 2 * math.PI / 4.5f;

        public static float Get(float x, EaseType easing)
        {
            return easing switch
            {
                EaseType.Linear => x,
                EaseType.Constant => math.floor(x),
                
                EaseType.InSine => 1 - math.cos(x * math.PI / 2),
                EaseType.OutSine => math.sin(x * math.PI / 2),
                EaseType.InOutSine => -(math.cos(math.PI * x) - 1) / 2,
                
                EaseType.InQuad => x * x,
                EaseType.OutQuad => 1 - math.pow(1 - x, 2),
                EaseType.InOutQuad => x < 0.5f ? 2 * x * x : 1 - math.pow(-2 * x + 2, 2) / 2,
                
                EaseType.InCubic => x * x * x,
                EaseType.OutCubic => 1 - math.pow(1 - x, 3),
                EaseType.InOutCubic => x < 0.5f ? 4 * x * x * x : 1 - math.pow(-2 * x + 2, 3) / 2,
                
                EaseType.InQuart => x * x * x * x,
                EaseType.OutQuart => 1 - math.pow(1 - x, 4),
                EaseType.InOutQuart => x < 0.5f ? 8 * x * x * x * x : 1 - math.pow(-2 * x + 2, 4) / 2,
                
                EaseType.InQuint => x * x * x * x * x,
                EaseType.OutQuint => 1 - math.pow(1 - x, 5),
                EaseType.InOutQuint => x < 0.5f ? 16 * x * x * x * x * x : 1 - math.pow(-2 * x + 2, 5) / 2,
                
                EaseType.InExpo => x == 0 ? 0 : math.pow(2, 10 * x - 10),
                EaseType.OutExpo => Mathf.Approximately(x, 1) ? 1 : 1 - math.pow(2, -10 * x),
                EaseType.InOutExpo => x == 0 ? 0 :
                    UtilsMath.Approximately(x, 1) ? 1 :
                    x < 0.5f ? math.pow(2, 20 * x - 10) / 2 : (2 - math.pow(2, -20 * x + 10)) / 2,
                
                EaseType.InCirc => 1 - math.sqrt(1 - math.pow(x, 2)),
                EaseType.OutCirc => math.sqrt(1 - math.pow(x - 1, 2)),
                EaseType.InOutCirc => x < 0.5f
                    ? (1 - math.sqrt(1 - math.pow(2 * x, 2))) / 2
                    : (math.sqrt(1 - math.pow(-2 * x + 2, 2)) + 1) / 2,
                
                EaseType.InBack => C3 * x * x * x - C1 * x * x,
                EaseType.OutBack => 1 + C3 * math.pow(x - 1, 3) + C1 * math.pow(x - 1, 2),
                EaseType.InOutBack => x < 0.5f
                    ? (math.pow(2 * x, 2) * ((C2 + 1) * 2 * x - C2)) / 2
                    : (math.pow(2 * x - 2, 2) * ((C2 + 1) * (x * 2 - 2) + C2) + 2) / 2,
                
                EaseType.InElastic => x == 0 ? 0 :
                    UtilsMath.Approximately(x, 1) ? 1 : -math.pow(2, 10 * x - 10) * math.sin((x * 10 - 10.75f) * C4),
                EaseType.OutElastic => x == 0 ? 0 :
                    UtilsMath.Approximately(x, 1) ? 1 : math.pow(2, -10 * x) * math.sin((x * 10 - 0.75f) * C4) + 1,
                EaseType.InOutElastic => x == 0 ? 0 :
                    UtilsMath.Approximately(x, 1) ? 1 :
                    x < 0.5f ? -(math.pow(2, 20 * x - 10) * math.sin((20 * x - 11.125f) * C5)) / 2 :
                    math.pow(2, -20 * x + 10) * math.sin((20 * x - 11.125f) * C5) / 2 + 1,
                
                _ => 0
            };
        }
    }
}