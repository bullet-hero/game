using BH.SDK.Models.Enum.Values;

namespace BH.Core.Models.Interfaces
{
    // use without boxing (T : unmanaged, IIntState)
    public interface IIntState
    {
        public IntType GetStateType();
        public int GetValue();
        public int GetValue2();
        public int GetAdditional();
    }
}