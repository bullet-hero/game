using System.Collections.Generic;
using BH.GameEditor;
using BH.GameEditor.Operations.Resources;
using BH.GameEditor.Services;
using BH.SDK.Models.Values;
using BH.SDK.Rules;
using BH.Services.GameEditor.Utils;
using BH.Services.Shared;

namespace BH.Services.GameEditor.Services
{
    /// <summary>
    /// Add/remove/update a CompositeCollider on the currently open level. Unlike
    /// textures/fonts/audios, colliders are pure data authored in-editor (see
    /// CompositeColliderEditorView) — no file/URI, no async load/validation step — so this is
    /// just operation dispatch + id allocation.
    /// </summary>
    public class LevelCollidersService
    {
        private readonly GameData _gameData;
        private readonly LevelEditor _levelEditor;
        private readonly OperationPool _operationPool;

        public LevelCollidersService(GameData gameData, LevelEditor levelEditor, OperationPool operationPool)
        {
            _gameData = gameData;
            _levelEditor = levelEditor;
            _operationPool = operationPool;
        }

        /// <summary> Creates a brand new collider from the given name/triangles, returning its freshly allocated id. </summary>
        public int AddCollider(string colliderName, List<TriangleCollider> triangles)
        {
            var colliderId = NextUserColliderId();
            var collider = new CompositeCollider(colliderId, colliderName, triangles);

            var operation = _operationPool.Get<OpLevelAddColliderResource>();
            operation.Init(collider);
            _levelEditor.Execute(operation, _gameData);
            return colliderId;
        }
        /// <summary> Replaces an existing collider's name/triangles in place (same id). </summary>
        public void UpdateCollider(int colliderId, string colliderName, List<TriangleCollider> triangles)
        {
            var operation = _operationPool.Get<OpLevelUpdateColliderResource>();
            operation.Init(colliderId, colliderName, triangles);
            _levelEditor.Execute(operation, _gameData);
        }
        public void RemoveCollider(int colliderId)
        {
            var operation = _operationPool.Get<OpLevelRemoveColliderResource>();
            operation.Init(colliderId);
            _levelEditor.Execute(operation, _gameData);
        }

        // User collider ids must be negative (IdRules.MaxUserColliderId = -1 is the
        // least-negative legal value) — allocate the next free one below whatever's already used.
        private int NextUserColliderId()
        {
            var min = IdRules.MaxUserColliderId + 1; // one above -1, i.e. 0
            foreach (var collider in _gameData.Level.Resources.CompositeShapes)
                if (collider.ColliderId < min) min = collider.ColliderId;
            return min - 1;
        }
    }
}
