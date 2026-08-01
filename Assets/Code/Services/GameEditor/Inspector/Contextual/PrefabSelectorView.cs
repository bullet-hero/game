using System;
using BH.Core.Services;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.Services.GameEditor.Settings;
using BH.Services.Shared;
using BH.Shared.Extensions;
using SimpleUITK;
using UniRx;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.Inspector.Contextual
{
    // Modal Prefab picker - same Open(current, onPicked)/grid/Pick shape as every other contextual
    // picker in this folder, but user-defined only (Level.Resources.Prefabs) - unlike Theme/Collider/
    // Effect, Prefab has no game-defined preset tier at all (see PrefabId's own doc comment). Cells
    // that would create a nested-prefab cycle (see PrefabMaterializer.WouldCreateCycle) are shown
    // disabled instead of hidden, so the author can see the prefab exists without being able to pick it.
    public class PrefabSelectorView : View
    {
        private readonly GameData _gameData;
        private readonly PrefabMaterializer _prefabMaterializer;
        private readonly EditorSettings _editorSettings;

        private readonly VisualElement _grid;
        private readonly Button _cancel;
        private readonly Button _close;

        private readonly CompositeDisposable _disposables = new(8);
        private Action<PrefabId> _onPicked;
        private PrefabId _currentPrefabId = PrefabId.Null;

        public PrefabSelectorView(GameData gameData, PrefabMaterializer prefabMaterializer,
            EditorSettings editorSettings, VisualElement root) : base(root)
        {
            _gameData = gameData;
            _prefabMaterializer = prefabMaterializer;
            _editorSettings = editorSettings;

            _grid = Root.Q<VisualElement>("prefab-selector-grid");
            _cancel = Root.Q<Button>("cancel");
            _close = Root.Q<Button>("close");
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            _cancel.SubscribeCallback<ClickEvent>(OnCancelClicked).AddTo(_disposables);
            _close.SubscribeCallback<ClickEvent>(OnCancelClicked).AddTo(_disposables);
        }
        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _disposables.Dispose();
        }
        protected override void HideImpl()
        {
            base.HideImpl();
            _onPicked = null;
            _currentPrefabId = PrefabId.Null;
            _grid.Clear();
        }

        /// <summary> Opens the picker, highlighting currentPrefabId's cell if it's in the grid (no highlight otherwise), invoking onPicked with the chosen prefabId once, or never if cancelled/closed. </summary>
        public void Open(PrefabId currentPrefabId, Action<PrefabId> onPicked)
        {
            _currentPrefabId = currentPrefabId;
            _onPicked = onPicked;
            Rebuild();
            Show();
        }

        private void Rebuild()
        {
            _grid.Clear();
            _grid.Add(CreateNoneCell());
            if (!_gameData.ValidLevel) return;

            foreach (var prefab in _gameData.Level.Resources.Prefabs.Values)
                _grid.Add(CreateCell(prefab));
        }

        // Explicit "clear the PrefabId" option - mirrors ParentSelectorView's "No Parent" cell.
        private VisualElement CreateNoneCell()
        {
            var cell = new VisualElement();
            cell.style.width = 120;
            cell.style.marginTop = 2;
            cell.style.marginRight = 2;
            cell.style.marginBottom = 2;
            cell.style.marginLeft = 2;
            cell.style.alignItems = Align.Center;

            var container = new VisualElement();
            container.AddToClassList("img1");
            container.style.width = Length.Percent(100);
            container.style.paddingTop = 8;
            container.style.paddingBottom = 8;
            container.style.alignItems = Align.Center;
            if (_currentPrefabId == PrefabId.Null)
                container.SetBorderColor(_editorSettings.SelectorCurrentColor, _editorSettings.SelectorCurrentBorderWidth);

            var nameLabel = new Label("None") { pickingMode = PickingMode.Ignore };
            nameLabel.AddToClassList("text1");
            nameLabel.style.fontSize = 16;
            nameLabel.style.whiteSpace = WhiteSpace.Normal;
            nameLabel.style.unityTextAlign = TextAnchor.UpperCenter;
            container.Add(nameLabel);

            cell.Add(container);
            cell.RegisterCallback<ClickEvent>(_ => Pick(PrefabId.Null));
            return cell;
        }

        private VisualElement CreateCell(Prefab prefab)
        {
            var cell = new VisualElement();
            cell.style.width = 120;
            cell.style.marginTop = 2;
            cell.style.marginRight = 2;
            cell.style.marginBottom = 2;
            cell.style.marginLeft = 2;
            cell.style.alignItems = Align.Center;

            var container = new VisualElement();
            container.AddToClassList("img1");
            container.style.width = Length.Percent(100);
            container.style.paddingTop = 8;
            container.style.paddingBottom = 8;
            container.style.alignItems = Align.Center;
            if (prefab.PrefabId == _currentPrefabId)
                container.SetBorderColor(_editorSettings.SelectorCurrentColor, _editorSettings.SelectorCurrentBorderWidth);

            var nameLabel = new Label(string.IsNullOrEmpty(prefab.Name) ? "(unnamed)" : prefab.Name)
                { pickingMode = PickingMode.Ignore };
            nameLabel.AddToClassList("text1");
            nameLabel.style.fontSize = 16;
            nameLabel.style.whiteSpace = WhiteSpace.Normal;
            nameLabel.style.unityTextAlign = TextAnchor.UpperCenter;
            container.Add(nameLabel);

            var infoLabel = new Label($"{prefab.Objects.Count} objects") { pickingMode = PickingMode.Ignore };
            infoLabel.AddToClassList("text1");
            infoLabel.style.fontSize = 12;
            infoLabel.style.marginTop = 2;
            infoLabel.style.unityTextAlign = TextAnchor.UpperCenter;
            container.Add(infoLabel);

            cell.Add(container);

            var wouldCycle = _prefabMaterializer.WouldCreateCycle(
                _gameData.ActivePrefabId, prefab.PrefabId, _gameData.Level);
            if (wouldCycle)
            {
                cell.SetEnabled(false);
            }
            else
            {
                cell.RegisterCallback<ClickEvent>(_ => Pick(prefab.PrefabId));
            }

            return cell;
        }

        private void OnCancelClicked(ClickEvent evt) => Hide();
        private void Pick(PrefabId prefabId)
        {
            var callback = _onPicked;
            Hide();
            callback?.Invoke(prefabId);
        }
    }
}
