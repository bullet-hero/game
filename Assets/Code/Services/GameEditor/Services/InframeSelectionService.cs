using System.Collections.Generic;
using BH.Core;
using BH.Core.Services;
using BH.GamePlayer;
using BH.Services.GameEditor.Models;
using BH.Services.GameEditor.Settings;
using BH.Services.Root.Utils;
using BH.Services.Shared;
using BH.Shared;
using BH.Shared.Utils;
using UniRx;
using Unity.Mathematics;
using UnityEngine.Scripting;

namespace BH.Services.GameEditor.Services
{
    public class InframeSelectionService : BaseInframeService
    {
        private readonly Dictionary<int, RectChildrenData> _rectangles;
        private readonly CompositeDisposable _disposables;

        private readonly SelectionService _selection;
        private readonly LevelStateInframePool _inframePool;
        private readonly LevelStateBuilder _builder;
        private readonly EditorSettings _settings;

        public InframeSelectionService(SelectionService selection,
            LevelStateInframePool inframePool, LevelStateBuilder builder,
            EditorSettings settings, GameData gameData, LevelPlayer player) : base(gameData, player)
        {
            _selection = selection;
            _inframePool = inframePool;
            _builder = builder;
            _settings = settings;

            _rectangles = new Dictionary<int, RectChildrenData>();
            _disposables = new CompositeDisposable();
        }

        protected override void Create(ref LevelState levelState)
        {
            _rectangles.EnsureCapacity(_selection.SelectedCount);
            foreach (var selectedId in _selection.SelectedIds)
            {
                var rect = Create(selectedId, ref levelState);
                _rectangles.Add(selectedId, rect);
            }

            _selection.OnAdd.Subscribe(OnAdd).AddTo(_disposables);
            _selection.OnRemove.Subscribe(OnRemove).AddTo(_disposables);
            return;

            void OnAdd(int objectId)
            {
                var rect = Create(objectId, ref GameData.LevelState);
                _rectangles.Add(objectId, rect);
            }
            void OnRemove(int objectId)
            {
                Destroy(_rectangles[objectId], ref GameData.LevelState);
                _rectangles.Remove(objectId);
            }
        }
        protected override void Destroy(ref LevelState levelState)
        {
            foreach (var rect in _rectangles.Values)
            {
                Destroy(rect, ref levelState);
            }
            _rectangles.Clear();
            _disposables.Clear();
        }
        protected override void Update(ref LevelState levelState, ref LevelFrameState levelFrameState)
        {
            foreach (var pair in _rectangles)
            {
                Update(pair.Key, pair.Value, ref levelState);
            }
        }
        
        private void Update(int objectId, RectChildrenData rect, ref LevelState levelState)
        {
            var colorStateSlice = levelState.TextureInstances.ColorStates[objectId];

            var values = colorStateSlice.Length == 0
                ? defaults.color4x4.InverseRGB()
                : colorStateSlice[0].GetValues1().InverseRGB();

            // c0 = BL, c1 = BR, c2 = TL, c3 = TR
            // Approximate scheme
            // xx - DF - DF - xx
            // |    |    |    |
            // DF - TL - TR - DF
            // |    |    |    |
            // DF - BL - BR - DF
            // |    |    |    |
            // xx - DF - DF - xx
            
            var colorsUp = new float4x4(values.c2, values.c3, _settings.InframeSelectionColor, _settings.InframeSelectionColor);
            var colorsRight = new float4x4(values.c1, _settings.InframeSelectionColor, values.c3, _settings.InframeSelectionColor);
            var colorsDown = new float4x4(_settings.InframeSelectionColor, _settings.InframeSelectionColor, values.c0, values.c1);
            var colorsLeft = new float4x4(_settings.InframeSelectionColor, values.c0, _settings.InframeSelectionColor, values.c2);
            rect.UpdateColors(colorsUp, colorsRight, colorsDown, colorsLeft, ref levelState);
        }
        private RectChildrenData Create(int objectId, ref LevelState levelState)
        {
            var rect = new RectChildrenData(_inframePool);
            rect.Create(_settings.InframeSelectionThickness, _settings.InframeSelectionColor, objectId, _builder, ref levelState);
            return rect;
        }
        private void Destroy(RectChildrenData rect, ref LevelState levelState)
        {
            rect.Destroy(_builder, ref levelState);
            rect.Dispose(_inframePool);
        }
    }
}