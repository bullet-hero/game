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
            if (IsBind) return;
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
    }
}