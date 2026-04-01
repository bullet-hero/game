using Unity.Entities;

namespace BH.Shared.Extensions
{
    public static class WorldExtensions
    {
        public static SystemHandle CreateAndInitSystem<T>(this World world, SystemAction<T> initAction) 
            where T : unmanaged, ISystem
        {
            var systemHandle = world.CreateSystem<T>();

            ref var system = ref world.Unmanaged.GetUnsafeSystemRef<T>(systemHandle);
            initAction(ref system);

            return systemHandle;
        }
    }
    
    public delegate void SystemAction<T>(ref T system) where T : unmanaged, ISystem;
}