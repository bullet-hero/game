using BH.Shared;
using BH.Shared.Extensions;
using BH.Shared.Utils;
using SimpleUITK;
using UniRx;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.ViewsUnmanaged.Timelines
{
    public abstract class BaseTimelineView : View
    {
        private readonly ScrollView _view;
        private readonly ScrollView _viewHorizontal;
        private readonly ScrollView _viewVertical;
        
        private readonly VisualElement _container;
        private readonly VisualElement _containerHorizontal;
        private readonly VisualElement _containerVertical;

        private readonly CompositeDisposable _disposables;
        
        protected BaseTimelineView(VisualElement root) : base(root)
        {
            _view = Root.Q<ScrollView>("timeline-view");
            _viewHorizontal = Root.Q<ScrollView>("timeline-horizontal-view");
            _viewVertical = Root.Q<ScrollView>("timeline-vertical-view");
            
            _container = _view.Q<VisualElement>("timeline-container");
            _containerHorizontal = _viewHorizontal.Q<VisualElement>("timeline-horizontal-container");
            _containerVertical = _viewVertical.Q<VisualElement>("timeline-vertical-container");

            _disposables = new CompositeDisposable(32);
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            _view.SubscribeCallback<PointerDownEvent>(View_OnDownEvent).AddTo(_disposables);
            _view.SubscribeCallback<PointerMoveEvent>(View_OnMoveEvent).AddTo(_disposables);
            _view.SubscribeCallback<PointerUpEvent>(View_OnUpEvent).AddTo(_disposables);
            
            _viewHorizontal.SubscribeCallback<PointerDownEvent>(ViewHorizontal_OnDownEvent).AddTo(_disposables);
            _viewHorizontal.SubscribeCallback<PointerMoveEvent>(ViewHorizontal_OnMoveEvent).AddTo(_disposables);
            _viewHorizontal.SubscribeCallback<PointerUpEvent>(ViewHorizontal_OnUpEvent).AddTo(_disposables);
            
            _viewVertical.SubscribeCallback<PointerDownEvent>(ViewVertical_OnDownEvent).AddTo(_disposables);
            _viewVertical.SubscribeCallback<PointerMoveEvent>(ViewVertical_OnMoveEvent).AddTo(_disposables);
            _viewVertical.SubscribeCallback<PointerUpEvent>(ViewVertical_OnUpEvent).AddTo(_disposables);
            
            _view.horizontalScroller.SubscribeValueChanged(View_OnScrollerHorizontal).AddTo(_disposables);
            _view.verticalScroller.SubscribeValueChanged(View_OnScrollerVertical).AddTo(_disposables);
            _viewHorizontal.horizontalScroller.SubscribeValueChanged(ViewHorizontal_OnScrollerHorizontal).AddTo(_disposables);
            _viewVertical.verticalScroller.SubscribeValueChanged(ViewVertical_OnScrollerVertical).AddTo(_disposables);
        }
        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _disposables.Dispose();
        }

        #region PointerEvents
        
        private void View_OnDownEvent(PointerDownEvent e) => OnDown(e, ScrollViewType.HorizontalVertical);
        private void View_OnMoveEvent(PointerMoveEvent e) => OnMove(e, ScrollViewType.HorizontalVertical);
        private void View_OnUpEvent(PointerUpEvent e) => OnUp(e, ScrollViewType.HorizontalVertical);
        
        private void ViewHorizontal_OnDownEvent(PointerDownEvent e) => OnDown(e, ScrollViewType.Horizontal);
        private void ViewHorizontal_OnMoveEvent(PointerMoveEvent e) => OnMove(e, ScrollViewType.Horizontal);
        private void ViewHorizontal_OnUpEvent(PointerUpEvent e) => OnUp(e, ScrollViewType.Horizontal);
        
        private void ViewVertical_OnDownEvent(PointerDownEvent e) => OnDown(e, ScrollViewType.Vertical);
        private void ViewVertical_OnMoveEvent(PointerMoveEvent e) => OnMove(e, ScrollViewType.Vertical);
        private void ViewVertical_OnUpEvent(PointerUpEvent e) => OnUp(e, ScrollViewType.Vertical);

        private enum ScrollViewType : byte
        {
            None = 0,
            Horizontal = 1,
            Vertical = 2,
            HorizontalVertical = 3,
        }

        private ScrollViewType _activeView = ScrollViewType.None;
        private float2 _startPosition;
        private float2 _startScrollerValues;

        private void OnDown(PointerDownEvent e, ScrollViewType type)
        {
            if (_activeView != ScrollViewType.None) return;
            _activeView = type;

            _startPosition = e.localPosition.ToFloat2();
            _startScrollerValues = new float2(_view.horizontalScroller.value, _view.verticalScroller.value);
            // Debug.Log($"{nameof(OnDown)} type={type} start={_startPosition}");
        }
        private void OnMove(PointerMoveEvent e, ScrollViewType type)
        {
            if (_activeView == ScrollViewType.None || _activeView != type) return;

            var position = e.localPosition.ToFloat2();
            
            var diffPosition = position - _startPosition;
            var diffValues = _startScrollerValues - diffPosition;
            // Debug.Log($"{nameof(OnMove)} type={type} diff={diffPosition}");
            
            if (_activeView != ScrollViewType.Vertical) SetHorizontal(diffValues.x);
            if (_activeView != ScrollViewType.Horizontal) SetVertical(diffValues.y);
        }
        private void OnUp(PointerUpEvent e, ScrollViewType type)
        {
            if (_activeView != type) return;
            _activeView = ScrollViewType.None;
            var position = e.localPosition.ToFloat2();
            var click = BHMath.Approximately(position, _startPosition);
            // Debug.Log($"{nameof(OnUp)} type={type} click={click}");
        }

        #endregion

        #region Scroll Events
        
        private void View_OnScrollerHorizontal()
        {
            Debug.Log($"{nameof(View_OnScrollerHorizontal)} {_view.horizontalScroller.value}");

            SetHorizontal(_view.horizontalScroller.value);
        }
        private void View_OnScrollerVertical()
        {
            Debug.Log($"{nameof(View_OnScrollerVertical)} {_view.verticalScroller.value}");
            
            SetVertical(_view.verticalScroller.value);
        }
        private void ViewHorizontal_OnScrollerHorizontal()
        {
            Debug.Log($"{nameof(ViewHorizontal_OnScrollerHorizontal)} {_viewHorizontal.horizontalScroller.value}");

            SetHorizontal(_viewHorizontal.horizontalScroller.value);
        }
        private void ViewVertical_OnScrollerVertical()
        {
            Debug.Log($"{nameof(ViewVertical_OnScrollerVertical)} {_viewVertical.verticalScroller.value}");

            SetVertical(_viewVertical.verticalScroller.value);
        }

        private void SetHorizontal(float value)
        {
            _view.horizontalScroller.value = value;
            _viewHorizontal.horizontalScroller.value = value;
        }
        private void SetVertical(float value)
        {
            _view.verticalScroller.value = value;
            _viewVertical.verticalScroller.value = value;
        }
        
        #endregion

        private float2 _sizeDelta;
        private float _scale = 1f;

        public float2 SizeDelta => _sizeDelta;
        public float Scale => _scale;
        
        public void SetSizeHorizontal(float value)
        {
            _sizeDelta.x = value;
            UpdateContainers();
        }
        public void SetSizeVertical(float value)
        {
            _sizeDelta.y = value;
            UpdateContainers();
        }
        public void SetSize(float2 value)
        {
            _sizeDelta = value;
            UpdateContainers();
        }
        public void SetScale(float value)
        {
            _scale = value;
            UpdateContainers();
        }
        private void UpdateContainers()
        {
            var size = _sizeDelta * _scale;
            var width = new StyleLength(size.x);
            var height = new StyleLength(size.y);
            
            _container.style.width = width;
            _containerHorizontal.style.width = width;
            _container.style.height = height;
            _containerVertical.style.height = height;
        }

        public void AddContent(VisualElement element, float2 position)
        {
            element.style.position = new StyleEnum<Position>(Position.Absolute);
            element.style.left = new StyleLength(position.x);
            element.style.top = new StyleLength(position.y);
            _container.Add(element);
        }
        public void AddContentHorizontal(VisualElement element, float position)
        {
            element.style.position = new StyleEnum<Position>(Position.Absolute);
            element.style.left = new StyleLength(position);
            element.style.top = new StyleLength(StyleKeyword.Auto);
            _containerHorizontal.Add(element);
        }
        public void AddContentVertical(VisualElement element, float position)
        {
            element.style.position = new StyleEnum<Position>(Position.Absolute);
            element.style.left = new StyleLength(StyleKeyword.Auto);
            element.style.top = new StyleLength(position);
            _containerVertical.Add(element);
        }
        
        public void EditContent(VisualElement element, float2 position)
        {
            element.style.left = new StyleLength(position.x);
            element.style.top = new StyleLength(position.y);
        }
        public void EditContentHorizontal(VisualElement element, float position)
        {
            element.style.left = new StyleLength(position);
        }
        public void EditContentVertical(VisualElement element, float position)
        {
            element.style.top = new StyleLength(position);
        }

        public void RemoveContent(VisualElement element, float2 position)
        {
            _container.Remove(element);
        }
        public void RemoveContentHorizontal(VisualElement element, float position)
        {
            _containerHorizontal.Remove(element);
        }
        public void RemoveContentVertical(VisualElement element, float position)
        {
            _containerVertical.Remove(element);
        }
    }
}