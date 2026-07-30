using System;
using BH.GameEditor;
using BH.GameEditor.Services;
using BH.SDK.Models.Objects;
using BH.Services.GameEditor.Settings;
using BH.Services.Shared;
using SimpleUITK;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.Inspector
{
    public abstract class BaseInspectorObjectView<TObject> : View where TObject : RectObject
    {
        protected readonly LevelEditor Editor;
        protected readonly OperationPool OperationPool;
        protected readonly EditorSettings EditorSettings;
        protected readonly GameData GameData;

        protected readonly CompositeDisposable BindDisposables;

        public TObject Object { get; private set; }

        public bool IsBind => Object != null;

        protected BaseInspectorObjectView(LevelEditor editor, OperationPool operationPool,
            EditorSettings editorSettings, GameData gameData, VisualElement root) : base(root)
        {
            Editor = editor;
            OperationPool = operationPool;
            EditorSettings = editorSettings;
            GameData = gameData;

            BindDisposables = new CompositeDisposable(16);
        }

        public void Bind(TObject obj)
        {
            if (IsBind)
            {
                if (Object == obj) return; // already showing this exact object - no-op

                // Was bound to a DIFFERENT object with no Unbind() in between - switch cleanly
                // instead of silently no-op'ing (the old bug: a stale IsBind left the foldout
                // showing/wired to whatever was bound first and never updated for later selections).
                UnbindImpl();
                BindDisposables.Clear();
            }
            Object = obj;
            Show();
            BindImpl();
        }
        public void Unbind()
        {
            if (!IsBind) return;
            UnbindImpl();
            Hide();
            BindDisposables.Clear();
            Object = null;
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            Hide();
        }
        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            BindDisposables.Dispose();
        }

        protected abstract void BindImpl();
        protected abstract void UnbindImpl();
        
        // Root here IS the shared "inspector-tab" Tab element (InspectorView/BaseInspectorObjectView
        // are all constructed with that same root, not a scoped sub-container) - the base View's
        // default ShowImpl/HideImpl would set an inline style.display on it, which (being higher
        // specificity than USS) permanently overrides whatever class-based show/hide TabView applies
        // when switching tabs away from "Object". No-op here so the tab's own visibility is left
        // entirely to TabView, exactly like InspectorTextureView already does for its own foldout.
        protected override void ShowImpl() { }
        protected override void HideImpl() { }
    }
}