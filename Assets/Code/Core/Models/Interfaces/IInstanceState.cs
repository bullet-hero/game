namespace BH.Core.Models.Interfaces
{
    public interface IInstanceState
    {
        public int GetStartFrame();
        public int GetEndFrame();
        public float GetStartTime();
        public float GetEndTime();
    }
}