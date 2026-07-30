using System;
using System.Collections.Generic;
using System.Linq;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Values;
using BH.SDK.Rules;
using BH.Services.GameEditor.Services;
using BH.Services.GameEditor.Settings;
using BH.Shared.Extensions;
using SimpleUITK;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.ViewsUnmanaged.Resources
{
    /// <summary>
    /// Big modal editor for a single CompositeCollider's triangles — opened fresh/empty to
    /// author a brand new collider, or pre-loaded (on a deep-copied working list) to edit an
    /// existing one. Every edit (add/remove a triangle, drag a vertex or type into a coordinate
    /// field — see CompositeColliderCanvas) only touches that local working list; nothing becomes
    /// a LevelEditorOperation until Save, which is the one and only point this talks to
    /// LevelCollidersService — a full create or a full replace, never per-edit.
    /// </summary>
    public class CompositeColliderEditorView : View
    {
        private readonly LevelCollidersService _collidersService;

        private readonly CompositeColliderCanvas _canvas;
        private readonly Button _newTriangle;
        private readonly Button _deleteTriangle;
        private readonly Button _save;
        private readonly Button _cancel;
        private readonly Button _close;

        private readonly TextField _colliderNameField;
        private readonly Label _colliderIdLabel;
        private readonly Label _triangleIndexLabel;
        // point 0/1/2 = Point1/Point2/Point3
        private readonly Label[] _pointLabels = new Label[3];
        // [point][axis] — point 0/1/2 = Point1/Point2/Point3, axis 0/1 = X/Y
        private readonly FloatField[,] _pointFields = new FloatField[3, 2];

        private readonly CompositeDisposable _disposables = new(16);

        private ColliderId _colliderId;
        private Action _onSaved;

        public CompositeColliderEditorView(LevelCollidersService collidersService, EditorSettings settings, VisualElement root) : base(root)
        {
            _collidersService = collidersService;

            var canvasContainer = Root.Q<VisualElement>("collider-editor-canvas-container");
            _canvas = new CompositeColliderCanvas(settings);
            _canvas.style.width = Length.Percent(100);
            _canvas.style.height = Length.Percent(100);
            canvasContainer.Add(_canvas);

            _newTriangle = Root.Q<Button>("collider-editor-new-triangle");
            _deleteTriangle = Root.Q<Button>("collider-editor-delete-triangle");
            _save = Root.Q<Button>("save");
            _cancel = Root.Q<Button>("cancel");
            _close = Root.Q<Button>("close");

            _colliderNameField = Root.Q<TextField>("collider-editor-name");
            _colliderIdLabel = Root.Q<Label>("collider-editor-collider-id");
            _triangleIndexLabel = Root.Q<Label>("collider-editor-triangle-index");

            _pointLabels[0] = Root.Q<Label>("collider-editor-p1");
            _pointLabels[1] = Root.Q<Label>("collider-editor-p2");
            _pointLabels[2] = Root.Q<Label>("collider-editor-p3");

            _pointFields[0, 0] = Root.Q<FloatField>("collider-editor-p1-x");
            _pointFields[0, 1] = Root.Q<FloatField>("collider-editor-p1-y");
            _pointFields[1, 0] = Root.Q<FloatField>("collider-editor-p2-x");
            _pointFields[1, 1] = Root.Q<FloatField>("collider-editor-p2-y");
            _pointFields[2, 0] = Root.Q<FloatField>("collider-editor-p3-x");
            _pointFields[2, 1] = Root.Q<FloatField>("collider-editor-p3-y");

            for (var point = 0; point < 3; point++)
            {
                var color = settings.ColliderPointColors[point];
                _pointLabels[point].style.color = color;
                for (var axis = 0; axis < 2; axis++)
                    _pointFields[point, axis].style.color = color;
            }
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            _newTriangle.SubscribeCallback<ClickEvent>(OnNewTriangleClicked).AddTo(_disposables);
            _deleteTriangle.SubscribeCallback<ClickEvent>(OnDeleteTriangleClicked).AddTo(_disposables);
            _save.SubscribeCallback<ClickEvent>(OnSaveClicked).AddTo(_disposables);
            _cancel.SubscribeCallback<ClickEvent>(OnCancelClicked).AddTo(_disposables);
            _close.SubscribeCallback<ClickEvent>(OnCancelClicked).AddTo(_disposables);

            for (var point = 0; point < 3; point++)
            for (var axis = 0; axis < 2; axis++)
            {
                var p = point;
                var a = axis;
                _pointFields[p, a].SubscribeCallbackValue(evt => OnPointFieldChanged(p, a, evt.newValue)).AddTo(_disposables);
            }

            _canvas.SelectionChanged.Subscribe(_ => RefreshSelectedTriangleFields()).AddTo(_disposables);
            _canvas.Changed.Subscribe(_ => RefreshSelectedTriangleFields()).AddTo(_disposables);
            RefreshSelectedTriangleFields();
        }
        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _canvas.Dispose();
            _disposables.Dispose();
        }
        protected override void HideImpl()
        {
            base.HideImpl();
            _colliderId = ColliderId.Null;
            _onSaved = null;
            _colliderNameField.SetValueWithoutNotify(string.Empty);
            _canvas.SetTriangles(Enumerable.Empty<TriangleCollider>());
        }

        /// <summary> Opens the editor empty, for authoring a brand new collider. </summary>
        public void OpenNew(Action onSaved = null)
        {
            _colliderId = ColliderId.Null;
            _onSaved = onSaved;
            _colliderNameField.SetValueWithoutNotify("New Collider");
            _canvas.SetTriangles(Enumerable.Empty<TriangleCollider>());
            RefreshSelectedTriangleFields();
            Show();
        }
        /// <summary> Opens the editor pre-loaded with an existing collider's name/triangles (deep-copied — nothing here touches the level until Save). </summary>
        public void OpenExisting(ColliderId colliderId, string colliderName, IReadOnlyList<TriangleCollider> triangles, Action onSaved = null)
        {
            _colliderId = colliderId;
            _onSaved = onSaved;
            _colliderNameField.SetValueWithoutNotify(colliderName);
            _canvas.SetTriangles(triangles.Select(t => t.Copy()));
            RefreshSelectedTriangleFields();
            Show();
        }

        private void UpdateDeleteButton() => _deleteTriangle.SetEnabled(_canvas.SelectedIndex >= 0);

        private void RefreshSelectedTriangleFields()
        {
            UpdateDeleteButton();

            _colliderIdLabel.text = _colliderId.IsEnabled()
                ? $"Collider Id: {_colliderId.value}" : "Collider Id: (new)";

            var index = _canvas.SelectedIndex;
            var triangle = _canvas.SelectedTriangle;
            _triangleIndexLabel.text = triangle != null ? $"Triangle: {index}" : "Triangle: —";

            for (var point = 0; point < 3; point++)
            for (var axis = 0; axis < 2; axis++)
                _pointFields[point, axis].SetEnabled(triangle != null);

            if (triangle == null) return;

            SetPointFieldsWithoutNotify(0, triangle.Point1);
            SetPointFieldsWithoutNotify(1, triangle.Point2);
            SetPointFieldsWithoutNotify(2, triangle.Point3);
        }
        private void SetPointFieldsWithoutNotify(int point, Vector2Value value)
        {
            _pointFields[point, 0].SetValueWithoutNotify(value.X);
            _pointFields[point, 1].SetValueWithoutNotify(value.Y);
        }

        // Clamping happens inside CompositeColliderCanvas.SetSelectedPoint (same [-0.5, 0.5]
        // bounds as dragging a vertex on the canvas) — RefreshSelectedTriangleFields afterwards
        // snaps the field back to whatever was actually stored if the typed value got clamped.
        private void OnPointFieldChanged(int point, int axis, float value)
        {
            var triangle = _canvas.SelectedTriangle;
            if (triangle == null) return;

            var current = point switch { 0 => triangle.Point1, 1 => triangle.Point2, _ => triangle.Point3 };
            var x = axis == 0 ? value : current.X;
            var y = axis == 1 ? value : current.Y;
            _canvas.SetSelectedPoint(point, x, y);
        }

        private void OnNewTriangleClicked(ClickEvent evt)
        {
            if (_canvas.Triangles.Count >= ValueRules.MaxColliderTriangles) return;
            _canvas.AddTriangle(new TriangleCollider());
        }
        private void OnDeleteTriangleClicked(ClickEvent evt) => _canvas.RemoveSelected();

        private void OnSaveClicked(ClickEvent evt)
        {
            var triangles = _canvas.Triangles.Select(t => t.Copy()).ToList();
            if (triangles.Count == 0)
            {
                Hide();
                return;
            }

            var colliderName = _colliderNameField.value;
            if (_colliderId.IsEnabled())
                _collidersService.UpdateCollider(_colliderId, colliderName, triangles);
            else
                _collidersService.AddCollider(colliderName, triangles);

            var callback = _onSaved;
            Hide();
            callback?.Invoke();
        }
        private void OnCancelClicked(ClickEvent evt) => Hide();
    }
}
