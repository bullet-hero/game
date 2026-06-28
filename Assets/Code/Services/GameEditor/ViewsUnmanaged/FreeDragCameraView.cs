using System.Collections.Generic;
using BH.Core.Utils;
using BH.Services.GameEditor.Settings;
using BH.Shared.Logging;
using BH.Shared.Utils;
using SimpleUITK;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Pool;
using UnityEngine.UIElements;

using PointerIdStatic = UnityEngine.UIElements.PointerId;

namespace BH.Services.GameEditor.ViewsUnmanaged
{
    public class FreeDragCameraView : View
    {
        private readonly Camera _camera;
        private readonly PanelSettings _panelSettings;
        private readonly CameraDragViewportSettings _settings;

        private const int MaxPointers = 4;
        private readonly ObjectPool<Entry> _pool;
        private readonly Dictionary<int, Entry> _entries;

        public FreeDragCameraView(Camera camera, PanelSettings panelSettings,
            CameraDragViewportSettings settings, VisualElement root) : base(root)
        {
            _camera = camera;
            _panelSettings = panelSettings;
            _settings = settings;
            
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
        
        private Vector3 _cameraStart;
        
        private void OnPointerDown(PointerDownEvent e)
        {
            if (_entries.Count >= MaxPointers)
            {
                BHLogger.LogWarning($"OnPointerDown, can't process more pointers than {MaxPointers}");
                return;
            }
            if (_entries.ContainsKey(e.pointerId))
            {
                BHLogger.LogWarning($"OnPointerDown, PointerId {e.pointerId} already in entries");
                return;
            }
            var entry = _pool.Get();
            OnDown(entry, e);
            _entries.Add(e.pointerId, entry);
            
            _cameraStart = _camera.transform.position;
        }

        private void OnPointerMove(PointerMoveEvent e)
        {
            if (_entries.Count >= MaxPointers)
            {
                BHLogger.LogWarning($"OnPointerMove, can't process more pointers than {MaxPointers}");
                return;
            }
            if (!_entries.TryGetValue(e.pointerId, out var entry))
            {
                // BHLogger.LogWarning($"OnPointerMove, PointerId {e.pointerId} not in entries");
                return;
            }
            OnMove(entry, e);
            
            switch (_entries.Count)
            {
                case 1:
                {
                    var delta = entry.LocalPosition - entry.StartLocalPosition;
                    var invertMultiplier = _settings.Invert ? new Vector2(-1f, -1f) : new Vector2(1f, 1f);
                    delta.x *= invertMultiplier.x * _settings.MoveSensitivity.x;
                    delta.y *= invertMultiplier.y * _settings.MoveSensitivity.y;
                
                    _camera.transform.position = _cameraStart + delta;
                    break;
                }
                case 2: // TODO broken on phones, need to test it more convenient
                {
                    var entries = GetEntries2();
                    var startDistance = GetStartDistance(entries.entry1, entries.entry2);
                    var distance = GetDistance(entries.entry1, entries.entry2);

                    var scaleFactor = startDistance / distance;
                    var newSize = math.clamp(_camera.orthographicSize * scaleFactor, _settings.MinSize, _settings.MaxSize);
                        
                    var oldScreenCenter = GetScreenPosition(entries.entry1, entries.entry2);
                    var oldWorldCenter = _camera.ScreenToLocal2D(_panelSettings, new float2(oldScreenCenter.x, oldScreenCenter.y));
                    _camera.orthographicSize = newSize;
                    
                    var screenCenter = GetScreenPosition(entries.entry1, entries.entry2);
                    var worldCenter = _camera.ScreenToLocal2D(_panelSettings, new float2(screenCenter.x, screenCenter.y));
                    var deltaWorld = oldWorldCenter - worldCenter;
                    _camera.transform.position = _cameraStart + new Vector3(deltaWorld.x, deltaWorld.y);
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
            
            switch (_entries.Count)
            {
                case 0:
                {
                    if (!entry.IsDragging)
                    {
                        Debug.Log($"Click {_camera.transform.position + entry.LocalPosition}");
                    }
                    break;
                }
                default:
                {
                    _cameraStart = _camera.transform.position;
                    break;
                }
            }
            
            OnUp(entry, e);
            _pool.Release(entry);
        }

        private void OnWheel(WheelEvent e)
        {
            var delta = e.delta.y;
            var scrollMultiplier = 1f + delta * _settings.WheelMultiplier;

            if (_settings.ZoomToMouse)
            {
                var lastScreenWorldPosition = Root.LocalToWorld(e.mousePosition);
                var lastWorldPosition = _camera.ScreenToLocal2D(_panelSettings, lastScreenWorldPosition);
                var size = _camera.orthographicSize * scrollMultiplier;
                size = Mathf.Clamp(size, _settings.MinSize, _settings.MaxSize);
                _camera.orthographicSize = size;
                
                var screenWorldPosition = Root.LocalToWorld(e.mousePosition);
                var worldPosition = _camera.ScreenToLocal2D(_panelSettings, screenWorldPosition);
                var deltaPos = worldPosition - lastWorldPosition;
                _camera.transform.position -= new Vector3(deltaPos.x, deltaPos.y);
            }
            else
            {
                var size = _camera.orthographicSize * scrollMultiplier;
                size = Mathf.Clamp(size, _settings.MinSize, _settings.MaxSize);
                _camera.orthographicSize = size;
            }
        }
        
        private void OnDown(Entry entry, PointerDownEvent e)
        {
            entry.PointerId = e.pointerId;
            var screenWorldPosition = Root.LocalToWorld(e.position);
            var worldPosition = _camera.ScreenToLocal2D(_panelSettings, screenWorldPosition);
            entry.StartScreenPosition = new Vector3(screenWorldPosition.x, screenWorldPosition.y);
            entry.StartLocalPosition = new Vector3(worldPosition.x, worldPosition.y);
            entry.ScreenPosition = entry.StartScreenPosition;
            entry.LocalPosition = entry.StartLocalPosition;
            entry.IsDown = true;
            // Debug.Log($"OnDown, PointerId={entry.PointerId}, Screen={entry.ScreenPosition}, World={entry.LocalPosition}");
        }
        private void OnMove(Entry entry, PointerMoveEvent e)
        {
            entry.IsDragging = true;
            var screenWorldPosition = Root.LocalToWorld(e.position);
            var worldPosition = _camera.ScreenToLocal2D(_panelSettings, screenWorldPosition);
            entry.ScreenPosition = new Vector3(screenWorldPosition.x, screenWorldPosition.y);
            entry.LocalPosition = new Vector3(worldPosition.x, worldPosition.y);
            // Debug.Log($"OnMove, PointerId={entry.PointerId}, Screen={entry.ScreenPosition}, World={entry.LocalPosition}");
        }
        private void OnUp(Entry entry, PointerUpEvent e)
        {
            var prevPointerId = entry.PointerId;
            entry.PointerId = PointerIdStatic.invalidPointerId;
            entry.StartScreenPosition = Vector3.zero;
            entry.StartLocalPosition = Vector3.zero;
            entry.ScreenPosition = Vector3.zero;
            entry.LocalPosition = Vector3.zero;
            entry.IsDown = false;
            entry.IsDragging = false;
            // Debug.Log($"OnUp, PointerId={prevPointerId}");
        }

        private static float GetStartDistance(Entry entry1, Entry entry2)
            => Vector2.Distance(entry1.StartScreenPosition, entry2.StartScreenPosition);
        private static float GetDistance(Entry entry1, Entry entry2)
            => Vector2.Distance(entry1.ScreenPosition, entry2.ScreenPosition);
            
        private static Vector3 GetStartScreenPosition(Entry entry1, Entry entry2)
            => (entry1.StartScreenPosition + entry2.StartScreenPosition) * 0.5f;
        private static Vector3 GetScreenPosition(Entry entry1, Entry entry2)
            => (entry1.ScreenPosition + entry2.ScreenPosition) * 0.5f;
            
        private static Vector3 GetStartLocalPosition(Entry entry1, Entry entry2)
            => (entry1.StartLocalPosition + entry2.StartLocalPosition) * 0.5f;
        private static Vector3 GetLocalPosition(Entry entry1, Entry entry2)
            => (entry1.LocalPosition + entry2.LocalPosition) * 0.5f;
        
        private class Entry
        {
            public int PointerId = PointerIdStatic.invalidPointerId;
            public Vector3 StartScreenPosition = Vector3.zero;
            public Vector3 ScreenPosition = Vector3.zero;
            public Vector3 StartLocalPosition = Vector3.zero;
            public Vector3 LocalPosition = Vector3.zero;
            
            public bool IsDown = false;
            public bool IsDragging = false;
            
            public bool IsValid => PointerId != PointerIdStatic.invalidPointerId;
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