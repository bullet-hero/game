using BH.Core.Components;
using Unity.Entities;
using Unity.Rendering;
using Unity.Transforms;
using UnityEngine.Rendering;

namespace BH.Core.Systems
{
    [DisableAutoCreation]
    public partial struct RenderSystem : ISystem
    {
        //public GameSettingsComponent Settings;
        
        private EntityQuery _renderQuery;
        
        public void OnCreate(ref SystemState state)
        {
            var entityManager = state.EntityManager;
            //var prototype = CreatePrototypeEntity(entityManager);
            
            /*var settingsQuery = state.GetEntityQuery(
                ComponentType.ReadOnly<GameSettingsComponent>()
            );
            if (settingsQuery.IsEmpty)
            {
                var settingsEntity = state.EntityManager.CreateEntity();
                state.EntityManager.AddComponentData(settingsEntity, 
                    new GameSettingsComponent());
            }
            
            state.RequireForUpdate<GameSettingsComponent>();
            var settings = SystemAPI.GetSingleton<GameSettingsComponent>();*/
        }
        public void OnUpdate(ref SystemState state)
        {
            foreach (var localToWorld in SystemAPI.Query<RefRW<LocalToWorld>>())
            {
                
            }
        }
        public void OnDestroy(ref SystemState state)
        {
            
        }
    }
}