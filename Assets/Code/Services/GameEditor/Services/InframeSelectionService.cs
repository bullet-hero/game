using BH.Core;
using BH.GamePlayer;
using BH.Services.GameEditor.Settings;
using BH.Services.Root.Utils;
using BH.Services.Shared;

namespace BH.Services.GameEditor.Services
{
    public class InframeSelectionService : BaseInframeService
    {
        private readonly EditorSettings _settings;

        public InframeSelectionService(EditorSettings settings,
            GameData gameData, LevelPlayer player) : base(gameData, player)
        {
            _settings = settings;
        }

        protected override void Create(ref LevelState levelState)
        {
            throw new System.NotImplementedException();
        }
        protected override void Destroy(ref LevelState levelState)
        {
            throw new System.NotImplementedException();
        }
        protected override void Update(ref LevelState levelState, ref LevelFrameState levelFrameState)
        {
            throw new System.NotImplementedException();
        }
    }
}