using System.Collections.Generic;
using BH.GameEditor;
using BH.GameEditor.Base;
using BH.GameEditor.Services;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Utils;
using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.Utils;
using BH.Services.Shared;
using SimpleUITK;
using UniRx;
using UnityEngine.UIElements;
using BH.Shared.Localization;

namespace BH.Services.GameEditor.Inspector
{
    // Binds a SET, held by ObjectId: OpLevelChangeObjectType REPLACES the RectObject instance, so Objects
    // re-resolves on every access and an unresolved id drops out. Design: Docs/Editor/INSPECTOR.md.

    public abstract class BaseInspectorObjectView<TObject> : View where TObject : RectObject
    {
        protected readonly LevelEditor Editor;
        protected readonly OperationPool OperationPool;
        protected readonly EditorSettings EditorSettings;
        protected readonly GameData GameData;

        /// <summary>Every inspector draws captions and enum values a level author reads.</summary>
        protected readonly ILocalizedText Loc;

        /// <summary>An enum member as the author reads it, falling back to its own name.</summary>
        protected string Localized<TEnum>(TEnum value) where TEnum : struct, System.Enum
            => Loc == null ? value.ToString() : Loc.GetOr(EnumKeys.Key(value), value.ToString());

        protected readonly CompositeDisposable BindDisposables;

        private readonly List<ObjectId> _objectIds = new();
        private readonly List<TObject> _resolved = new();
        private readonly List<ObjectId> _resolvedIds = new();

        /// <summary> Every currently bound target, re-resolved from the active scope on access. </summary>
        public IReadOnlyList<TObject> Objects
        {
            get
            {
                Resolve();
                return _resolved;
            }
        }

        /// <summary>
        /// The representative target: what a single-value read shows when the targets agree (the first of
        /// them otherwise). Null once nothing is bound, guard with <see cref="IsBind"/>.
        /// </summary>
        public TObject Object
        {
            get
            {
                Resolve();
                return _resolved.Count > 0 ? _resolved[0] : null;
            }
        }

        /// <summary> The ids of <see cref="Objects"/> - already filtered to what still resolves. </summary>
        public IReadOnlyList<ObjectId> ObjectIds
        {
            get
            {
                Resolve();
                return _resolvedIds;
            }
        }

        public bool IsBind => Objects.Count > 0;
        public bool IsMulti => Objects.Count > 1;

        protected BaseInspectorObjectView(LevelEditor editor, OperationPool operationPool,
            EditorSettings editorSettings, GameData gameData, ILocalizedText loc, VisualElement root)
            : base(root)
        {
            Loc = loc;
            Editor = editor;
            OperationPool = operationPool;
            EditorSettings = editorSettings;
            GameData = gameData;

            BindDisposables = new CompositeDisposable(16);
        }

        public void Bind(TObject obj) => Bind(new[] { obj });

        public void Bind(IReadOnlyList<TObject> objects)
        {
            if (objects == null || objects.Count == 0)
            {
                Unbind();
                return;
            }
            if (SameTargets(objects)) return; // already showing exactly these - nothing to rewire

            if (_objectIds.Count > 0)
            {
                // Was bound to a DIFFERENT set with no Unbind() in between - switch cleanly instead
                // of silently no-op'ing (the old bug: a stale IsBind left the foldout showing/wired
                // to whatever was bound first and never updated for later selections).
                UnbindImpl();
                BindDisposables.Clear();
            }

            _objectIds.Clear();
            for (var i = 0; i < objects.Count; i++)
                _objectIds.Add(objects[i].ObjectId);

            Show();
            BindImpl();
        }
        public void Unbind()
        {
            if (_objectIds.Count == 0) return;
            UnbindImpl();
            Hide();
            BindDisposables.Clear();
            _objectIds.Clear();
            _resolved.Clear();
            _resolvedIds.Clear();
        }

        /// <summary>
        /// One operation per bound target, applied as a single undo step. <paramref name="init"/>
        /// returns false to skip a target - use it for the per-target "already this value" check
        /// that a single-selection view used to do with an early return.
        /// </summary>
        protected bool ExecuteForAll<TOperation>(System.Func<TOperation, TObject, bool> init)
            where TOperation : LevelEditorOperation
            => Editor.ExecuteForEach(OperationPool, GameData, Objects, init);

        /// <summary> Runs <paramref name="refresh"/> after every applied edit for as long as this
        /// binding lasts - at once while the inspector is on screen, and once when it next is while
        /// it is not (see HiddenRefreshGate). Call from BindImpl. </summary>
        protected void RefreshOnEveryEdit(System.Action refresh)
        {
            var gate = new HiddenRefreshGate(Root, refresh).AddTo(BindDisposables);
            Editor.AnyApplied.Subscribe(_ => gate.Request()).AddTo(BindDisposables);
        }

        protected bool ExecuteForAll<TOperation>(System.Action<TOperation, TObject> init)
            where TOperation : LevelEditorOperation
            => Editor.ExecuteForEach(OperationPool, GameData, Objects, init);

        private bool SameTargets(IReadOnlyList<TObject> objects)
        {
            if (objects.Count != _objectIds.Count) return false;
            for (var i = 0; i < objects.Count; i++)
                if (objects[i].ObjectId != _objectIds[i]) return false;
            return true;
        }
        private void Resolve()
        {
            _resolved.Clear();
            _resolvedIds.Clear();
            var scope = GameData?.ActiveObjectScope;
            if (scope == null) return;

            for (var i = 0; i < _objectIds.Count; i++)
            {
                if (!scope.TryGetObject(_objectIds[i], out var obj)) continue;
                if (obj is not TObject typed) continue;
                _resolved.Add(typed);
                _resolvedIds.Add(_objectIds[i]);
            }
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

        // Root is the shared "inspector-tab" Tab: the base ShowImpl would set an inline display that beats
        // TabView's class-based show/hide. Left to TabView, like InspectorShapeView.
        protected override void ShowImpl() { }
        protected override void HideImpl() { }
    }
}
