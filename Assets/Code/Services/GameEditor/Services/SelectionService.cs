using System.Collections.Generic;
using BH.Core;
using BH.Services.Root.Services;
using BH.Services.Root.Utils;
using BH.Services.Shared;

namespace BH.Services.GameEditor.Services
{
    public class SelectionService : BaseInframeServiceNoTick
    {
        private List<int> _selectedIds;
        private List<int> _selectionIds;
        
        public SelectionService(GameResources gameResources, GameData gameData) : base(gameData)
        {
            _selectedIds = new List<int>();
            _selectionIds = new List<int>();
        }

        protected override void Create(ref LevelState levelState)
        {
            throw new System.NotImplementedException();
        }
        protected override void Destroy(ref LevelState levelState)
        {
            throw new System.NotImplementedException();
        }
    }
}