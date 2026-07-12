using System.Collections.Generic;
using BH.Core.Utils;
using BH.Services.GameEditor.Services;
using BH.Services.GameEditor.Settings;
using BH.Services.Shared;
using BH.Shared.Extensions;
using BH.Shared.Logging;
using BH.Shared.Transforms;
using BH.Shared.Utils;
using SimpleUITK;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Pool;
using UnityEngine.UIElements;

using PointerIdStatic = UnityEngine.UIElements.PointerId;

namespace BH.Services.GameEditor.ViewsUnmanaged
{
    public class EditorInputCameraView : View
    {
        private readonly Camera _camera;
        private readonly PanelSettings _panelSettings;
        private readonly SelectionService _selection;
        private readonly CameraDragViewportSettings _settings;
        private readonly KeybindingsService _keybindings;

        private const int MaxPointers = 2;
        private readonly ObjectPool<Entry> _pool;
        private readonly Dictionary<int, Entry> _entries;

        public EditorInputCameraView(Camera camera, PanelSettings panelSettings, SelectionService selection,
            CameraDragViewportSettings settings, KeybindingsService keybindings, VisualElement root) : base(root)
        {
            _camera = camera;
            _panelSettings = panelSettings;
            _selection = selection;
            _settings = settings;
            _keybindings = keybindings;

            _pool = ObjectPoolFactory.CreateDefault<Entry>(MaxPointers);
            _entries = new Dictionary<int, Entry>(MaxPointers);
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            Root.RegisterCallback<PointerDownEvent>(OnPointerDown);
            Root.RegisterCallback<PointerMoveEvent>(OnPointerMove);
            Root.RegisterCallback<PointerUpEvent>(OnPointerUp);
            Root.RegisterCallback<WheelEvent>(OnWheel);

            _camera.transform.position = _settings.DefaultPosition;
            _camera.orthographicSize = _settings.DefaultSize;
        }

        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            Root.UnregisterCallback<PointerDownEvent>(OnPointerDown);
            Root.UnregisterCallback<PointerMoveEvent>(OnPointerMove);
            Root.UnregisterCallback<PointerUpEvent>(OnPointerUp);
            Root.UnregisterCallback<WheelEvent>(OnWheel);
        }

        public void FocusCamera(RectTransform2D cameraTransform)
        {
            _camera.transform.position = cameraTransform.position.ToVector3();
            _camera.orthographicSize = CameraMath.CalculateRealFitHeight(cameraTransform.size, _camera.aspect) * 0.5f;
            
            _cameraStart = _camera.transform.position.ToFloat2();
            _cameraSize = _camera.orthographicSize;
            
            foreach (var remainingEntry in _entries.Values)
                UpdateStart(remainingEntry);
        }
        
        private float2 _cameraStart;
        private float _cameraSize;
        
        private void OnPointerDown(PointerDownEvent e)
        {
            if (_entries.Count >= MaxPointers)
            {
                // BHLogger.LogWarning($"OnPointerDown, can't process more pointers than {MaxPointers}");
                return;
            }
            if (_entries.ContainsKey(e.pointerId))
            {
                BHLogger.LogWarning($"OnPointerDown, PointerId {e.pointerId} already in entries");
                return;
            }
            var entry = _pool.Get();
            Start(entry, e.pointerId, e.position);
            _entries.Add(e.pointerId, entry);

            // === (fix #1) === без захвата PointerMoveEvent/PointerUpEvent перестают доставляться
            // Root, как только палец физически выходит за его границы — на мобильном это обычное
            // дело при разведении двух пальцев в стороны (в отличие от мыши на десктопе, где курсор
            // почти всегда остаётся в пределах окна). Каждый pointerId захватывается независимо —
            // оба пальца могут быть захвачены одним и тем же Root одновременно без конфликта.
            Root.CapturePointer(e.pointerId);
            
            _cameraStart = _camera.transform.position.ToFloat2();
            _cameraSize = _camera.orthographicSize;
        }

        private void OnPointerMove(PointerMoveEvent e)
        {
            // === (fix #2) === ЗДЕСЬ был баг, из-за которого pinch не мог сработать в принципе:
            // раньше тут стояло `if (_entries.Count >= MaxPointers) return;` — то есть метод выходил
            // ИМЕННО в тот момент, когда на экране оказывались оба пальца (_entries.Count == 2 ==
            // MaxPointers), то есть ровно тогда, когда pinch-ветка ниже единственный раз должна
            // была сработать. TryGetValue ниже и так корректно игнорирует любой untracked pointerId,
            // отдельная проверка на Count тут была лишней и одновременно неверной.
            if (!_entries.TryGetValue(e.pointerId, out var entry))
            {
                // BHLogger.LogWarning($"OnPointerMove, PointerId {e.pointerId} not in entries");
                return;
            }
            Update(entry, e.position);
            
            switch (_entries.Count)
            {
                case 1: // pan or drag
                {
                    var delta = entry.LocalPosition - entry.StartLocalPosition;
                    var invertMultiplier = _settings.InvertMultiplier;
                    delta.x *= invertMultiplier.x * _settings.MoveSensitivity.x;
                    delta.y *= invertMultiplier.y * _settings.MoveSensitivity.y;
                    
                    _camera.transform.position = (_cameraStart + delta).ToVector3();
                    break;
                }
                case 2: // pinch to zoom
                {
                    var entries = GetEntries2();
                    var startDistance = GetStartDistance(entries.entry1, entries.entry2);

                    if (startDistance <= _settings.PinchToZoomEpsilon) break;

                    var distance = GetDistance(entries.entry1, entries.entry2);

                    var oldScreenCenter = GetStartScreenPosition(entries.entry1, entries.entry2);
                    var oldLocalCenter = _camera.ScreenToLocal2D(_panelSettings, oldScreenCenter);

                    var scaleFactor = startDistance / distance;
                    var newSize = math.clamp(_cameraSize * scaleFactor, _settings.MinSize, _settings.MaxSize);
                    _camera.orthographicSize = newSize;

                    var screenCenter = GetScreenPosition(entries.entry1, entries.entry2);
                    var localCenter = _camera.ScreenToLocal2D(_panelSettings, screenCenter);
                    var delta = oldLocalCenter - localCenter;

                    _cameraStart += delta;
                    _camera.transform.position = _cameraStart.ToVector3();
                    _cameraSize = _camera.orthographicSize;

                    // Update start positions for PinchToZoom
                    entries.entry1.UpdateStartPositions();
                    entries.entry2.UpdateStartPositions();

                    break;
                }
            }
        }

        private void OnPointerUp(PointerUpEvent e)
        {
            if (!_entries.ContainsKey(e.pointerId))
            {
                BHLogger.LogWarning($"OnPointerUp, PointerId {e.pointerId} not in entries");
                return;
            }
            _entries.Remove(e.pointerId, out var entry);

            // === (fix #1) === симметрично CapturePointer из OnPointerDown
            if (Root.HasPointerCapture(e.pointerId))
                Root.ReleasePointer(e.pointerId);
            
            _cameraStart = _camera.transform.position.ToFloat2();
            _cameraSize = _camera.orthographicSize;
            
            switch (_entries.Count)
            {
                case 0:
                {
                    if (!entry.IsDragging)
                    {
                        OnClick(e, entry);
                    }
                    break;
                }
                default:
                {
                    // Update start positions for PinchToZoom
                    foreach (var remainingEntry in _entries.Values)
                        UpdateStart(remainingEntry);
                    break;
                }
            }
            
            entry.Reset();
            _pool.Release(entry);
        }

        private void OnClick(PointerUpEvent e, Entry entry)
        {
            var worldPosition = _cameraStart + entry.LocalPosition;
            _selection.Process(worldPosition, _keybindings.ControlAction.IsPressed());
        }

        private void OnWheel(WheelEvent e)
        {
            var delta = e.delta.y;
            var scrollMultiplier = 1f + delta * _settings.WheelMultiplier;
            var newSize = math.clamp(_camera.orthographicSize * scrollMultiplier,
                _settings.MinSize, _settings.MaxSize);

            if (_settings.ZoomToMouse)
            {
                var lastScreenWorldPosition = Root.LocalToWorld(e.mousePosition);
                var lastWorldPosition = _camera.ScreenToLocal2D(_panelSettings, lastScreenWorldPosition);
                
                _camera.orthographicSize = newSize;
                
                var screenWorldPosition = Root.LocalToWorld(e.mousePosition);
                var worldPosition = _camera.ScreenToLocal2D(_panelSettings, screenWorldPosition);
                var deltaPos = worldPosition - lastWorldPosition;
                _camera.transform.position -= deltaPos.ToVector3();
            }
            else
            {
                _camera.orthographicSize = newSize;
            }
        }
        
        private void Start(Entry entry, int pointerId, Vector3 inputPosition)
        {
            entry.PointerId = pointerId;
            entry.StartScreenPosition = Root.LocalToWorld(inputPosition);
            entry.StartLocalPosition = _camera.ScreenToLocal2D(_panelSettings, entry.StartScreenPosition);
            entry.ScreenPosition = entry.StartScreenPosition;
            entry.LocalPosition = entry.StartLocalPosition;
            entry.IsDown = true;
            // Debug.Log($"OnDown, PointerId={entry.PointerId}, Screen={entry.ScreenPosition}, World={entry.LocalPosition}");
        }
        private void Update(Entry entry, Vector3 inputPosition)
        {
            entry.IsDragging = true;
            entry.ScreenPosition = Root.LocalToWorld(inputPosition);
            entry.LocalPosition = _camera.ScreenToLocal2D(_panelSettings, entry.ScreenPosition);
            // Debug.Log($"Update, PointerId={entry.PointerId}, Screen={entry.ScreenPosition}, World={entry.LocalPosition}");
        }
        private void UpdateStart(Entry entry)
        {
            entry.IsDragging = true;
            entry.StartScreenPosition = entry.ScreenPosition;
            entry.StartLocalPosition = _camera.ScreenToLocal2D(_panelSettings, entry.ScreenPosition);
            // Debug.Log($"UpdateStart, PointerId={entry.PointerId}, Screen={entry.ScreenPosition}, World={entry.LocalPosition}");
        }

        private static float GetStartDistance(Entry entry1, Entry entry2)
            => Vector2.Distance(entry1.StartScreenPosition, entry2.StartScreenPosition);
        private static float GetDistance(Entry entry1, Entry entry2)
            => Vector2.Distance(entry1.ScreenPosition, entry2.ScreenPosition);
            
        private static float2 GetStartScreenPosition(Entry entry1, Entry entry2)
            => (entry1.StartScreenPosition + entry2.StartScreenPosition) * 0.5f;
        private static float2 GetScreenPosition(Entry entry1, Entry entry2)
            => (entry1.ScreenPosition + entry2.ScreenPosition) * 0.5f;
            
        private static float2 GetStartLocalPosition(Entry entry1, Entry entry2)
            => (entry1.StartLocalPosition + entry2.StartLocalPosition) * 0.5f;
        private static float2 GetLocalPosition(Entry entry1, Entry entry2)
            => (entry1.LocalPosition + entry2.LocalPosition) * 0.5f;
        
        private class Entry
        {
            public int PointerId = PointerIdStatic.invalidPointerId;
            public float2 StartScreenPosition = float2.zero;
            public float2 ScreenPosition = float2.zero;
            public float2 StartLocalPosition = float2.zero;
            public float2 LocalPosition = float2.zero;
            
            public bool IsDown = false;
            public bool IsDragging = false;
            
            public bool IsValid => PointerId != PointerIdStatic.invalidPointerId;

            public void UpdateStartPositions()
            {
                StartScreenPosition = ScreenPosition;
                StartLocalPosition = LocalPosition;
            }
            public void Reset()
            {
                // var prevPointerId = PointerId;
                PointerId = PointerIdStatic.invalidPointerId;
                StartScreenPosition = float2.zero;
                StartLocalPosition = float2.zero;
                ScreenPosition = float2.zero;
                LocalPosition = float2.zero;
                IsDown = false;
                IsDragging = false;
                // Debug.Log($"Reset, PointerId={prevPointerId}");
            }
        }
        
        private Entry GetEntries1()
        {
            using var enumerator = _entries.Values.GetEnumerator();
            enumerator.MoveNext();
            return enumerator.Current;
        }
        private (Entry entry1, Entry entry2) GetEntries2()
        {
            using var enumerator = _entries.Values.GetEnumerator();
            enumerator.MoveNext();
            var entry1 = enumerator.Current;
            enumerator.MoveNext();
            var entry2 = enumerator.Current;
            return (entry1, entry2);
        }
        private (Entry entry1, Entry entry2, Entry entry3) GetEntries3()
        {
            using var enumerator = _entries.Values.GetEnumerator();
            enumerator.MoveNext();
            var entry1 = enumerator.Current;
            enumerator.MoveNext();
            var entry2 = enumerator.Current;
            enumerator.MoveNext();
            var entry3 = enumerator.Current;
            return (entry1, entry2, entry3);
        }
        private (Entry entry1, Entry entry2, Entry entry3, Entry entry4) GetEntries4()
        {
            using var enumerator = _entries.Values.GetEnumerator();
            enumerator.MoveNext();
            var entry1 = enumerator.Current;
            enumerator.MoveNext();
            var entry2 = enumerator.Current;
            enumerator.MoveNext();
            var entry3 = enumerator.Current;
            enumerator.MoveNext();
            var entry4 = enumerator.Current;
            return (entry1, entry2, entry3, entry4);
        }
    }
}