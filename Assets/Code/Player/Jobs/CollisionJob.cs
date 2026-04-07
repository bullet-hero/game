using Unity.Jobs;

namespace BH.Player.Jobs
{
    public struct CollisionJob : IJobParallelFor
    {
        public void Execute(int index)
        {
            // TODO make sure replace instanceId to entityId, https://www.youtube.com/watch?v=i6HbZiPIUhQ
        }
    }
}