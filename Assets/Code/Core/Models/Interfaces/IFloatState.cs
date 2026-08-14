using BH.SDK.Models.Enums.Values;

namespace BH.Core.Models.Interfaces
{
    // use without boxing (T : unmanaged, IFloatState)
    public interface IFloatState
    {
        public FloatType GetStateType();
        public float GetValue();
        public float GetValue2();
        public float GetAdditional();
    }
}