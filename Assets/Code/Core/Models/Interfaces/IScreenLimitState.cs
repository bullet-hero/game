using BH.SDK.Models.Enums.Values;

namespace BH.Core.Models.Interfaces
{
    public interface IScreenLimitState
    {
        public ScreenLimitType GetStateType();
        public float GetValue1();
        public float GetValue2();
    }
}