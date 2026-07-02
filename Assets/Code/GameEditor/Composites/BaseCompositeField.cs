using System;
using BH.Core;
using BH.GameEditor.Services;
using BH.SDK.Models;
using UniRx;
using UnityEngine.UIElements;

namespace BH.GameEditor.Composites
{
    public abstract class BaseCompositeField<TField> : IDisposable
    {
        public readonly LevelEditor Editor;
        public readonly OperationPool Pool;
        public readonly VisualElement Root;
        public readonly CompositeDisposable Disposables;
        
        public bool IsBind { get; private set; }

        protected BaseCompositeField(LevelEditor editor, OperationPool pool, VisualElement root)
        {
            Editor = editor;
            Pool = pool;
            Root = root;
            Disposables = new CompositeDisposable();
        }

        public void Bind(Level level, LevelMeta meta, ref LevelState state)
        {
            if (IsBind) return;
            IsBind = true;
            
            BindImpl(level, meta, ref state);
        }
        public void Unbind()
        {
            if (!IsBind) return;
            IsBind = false;
            
            UnbindImpl();
            Disposables.Clear();
        }

        protected abstract void BindImpl(Level level, LevelMeta meta, ref LevelState state);
        protected virtual void UnbindImpl() { }

        public void Dispose()
        {
            Unbind();
        }
    }
}