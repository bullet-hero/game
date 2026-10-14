using System;
using System.Collections.Generic;
using BH.SDK.Models;
using BH.SDK.Models.Values;
using BH.Services.Shared;
using BH.Services.Shared.ShapeMesh;
using BH.Shared.Extensions;
using BH.Shared.Localization;
using SimpleUITK;
using UnityEngine.UIElements;

namespace BH.Services.AvatarHub.Views
{
    // The level editor's vertex canvas over one of the skin's own meshes. It edits a graph and hands the
    // triangles back on OK; what they replace is the caller's business.

    /// <summary> A modal that draws or redraws one of a skin's own meshes. </summary>
    public class AvatarMeshEditorView : View
    {
        private const string TitleKey = "menu_avatar_mesh-title";
        private const string PointsKey = "menu_avatar_mesh-points";
        private const string EdgesKey = "menu_avatar_mesh-edges";
        private const string DeleteKey = "menu_avatar_delete";
        private const string ClearKey = "menu_avatar_mesh-clear";
        private const string OkKey = "menu_avatar_ok";
        private const string CancelKey = "menu_avatar_cancel";
        private const string EmptyKey = "menu_avatar_mesh-empty";

        private static readonly List<Vector2Value> SquareVertices = new()
            { new(-0.5f, -0.5f), new(0.5f, -0.5f), new(0.5f, 0.5f), new(-0.5f, 0.5f) };

        private static readonly List<int> SquareIndices = new() { 0, 1, 2, 0, 2, 3 };

        private readonly ILocalizedText _text;
        private readonly KeybindingsService _keybindings;

        private readonly ShapeMeshGraph _graph = new();
        private readonly ShapeMeshCanvas _canvas;
        private readonly Label _title;
        private readonly Label _error;
        private readonly Button[] _modes;
        private readonly Button _clear;
        private readonly Button _ok;
        private readonly Button _cancel;

        private IDisposable _backdrop;
        private IDisposable _cancelDisposable;
        private Action<List<Vector2Value>, List<int>> _onSaved;

        public AvatarMeshEditorView(ILocalizedText text, KeybindingsService keybindings, VisualElement root)
            : base(root, ManagedMode.View)
        {
            _text = text;
            _keybindings = keybindings;

            _canvas = new ShapeMeshCanvas(new ShapeMeshStyle(), _graph)
            {
                style = { width = Length.Percent(100), height = Length.Percent(100) },
            };
            Root.Q("mesh-canvas").Add(_canvas);

            _title = Root.Q<Label>("mesh-title");
            _error = Root.Q<Label>("mesh-error");
            _modes = new[] { Root.Q<Button>("mesh-points"), Root.Q<Button>("mesh-edges"), Root.Q<Button>("mesh-delete") };
            _clear = Root.Q<Button>("mesh-clear");
            _ok = Root.Q<Button>("mesh-ok");
            _cancel = Root.Q<Button>("mesh-cancel");
        }

        /// <summary> Opens on <paramref name="mesh"/>, or on a square to start from when it is null.
        /// <paramref name="onSaved"/> receives the triangles OK accepted. </summary>
        public void Open(AvatarSkinShape mesh, Action<List<Vector2Value>, List<int>> onSaved)
        {
            _onSaved = onSaved;
            _graph.Load(mesh?.Vertices ?? SquareVertices, mesh?.Indices ?? SquareIndices);
            _canvas.Refresh();
            SetMode(ShapeMeshCanvas.Mode.Points);
            _error.text = string.Empty;
            Show();
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            _modes[0].RegisterCallback<ClickEvent>(_ => SetMode(ShapeMeshCanvas.Mode.Points));
            _modes[1].RegisterCallback<ClickEvent>(_ => SetMode(ShapeMeshCanvas.Mode.Edges));
            _modes[2].RegisterCallback<ClickEvent>(_ => SetMode(ShapeMeshCanvas.Mode.Delete));
            _clear.RegisterCallback<ClickEvent>(_ => ClearGraph());
            _ok.RegisterCallback<ClickEvent>(_ => Accept());
            _cancel.RegisterCallback<ClickEvent>(_ => Hide());
            _backdrop = Root.Q("backdrop").SubscribeBackdropClose(Hide);
        }

        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _backdrop?.Dispose();
            _canvas.Dispose();
        }

        protected override void ShowImpl()
        {
            base.ShowImpl();
            _cancelDisposable = _keybindings.SubscribeCancelWindow(Hide);

            _title.text = _text.Get(TitleKey);
            _modes[0].text = _text.Get(PointsKey);
            _modes[1].text = _text.Get(EdgesKey);
            _modes[2].text = _text.Get(DeleteKey);
            _clear.text = _text.Get(ClearKey);
            _ok.text = _text.Get(OkKey);
            _cancel.text = _text.Get(CancelKey);
        }

        protected override void HideImpl()
        {
            base.HideImpl();
            _cancelDisposable?.Dispose();
            _onSaved = null;
        }

        private void SetMode(ShapeMeshCanvas.Mode mode)
        {
            _canvas.ActiveMode = mode;
            for (var i = 0; i < _modes.Length; i++)
                _modes[i].EnableInClassList("avatar-hub-chip--on", i == (int)mode);
        }

        private void ClearGraph()
        {
            _graph.Clear();
            _canvas.Refresh();
        }

        private void Accept()
        {
            _graph.Build(out var vertices, out var indices);
            if (indices.Count < 3)
            {
                _error.text = _text.Get(EmptyKey);
                return;
            }

            var onSaved = _onSaved;
            Hide();
            onSaved?.Invoke(vertices, indices);
        }
    }
}
