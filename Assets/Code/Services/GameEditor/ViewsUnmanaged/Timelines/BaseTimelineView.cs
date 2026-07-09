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
        
        private readonly VisualElement _containerContent;
        private readonly VisualElement _containerInput;
        private readonly VisualElement _containerHorizontalContent;
        private readonly VisualElement _containerHorizontalInput;
        private readonly VisualElement _containerVerticalContent;
        private readonly VisualElement _containerVerticalInput;

        private readonly CompositeDisposable _disposables;
        
        protected BaseTimelineView(VisualElement root) : base(root)
        {
            _view = Root.Q<ScrollView>("timeline-view");
            _viewHorizontal = Root.Q<ScrollView>("timeline-horizontal-view");
            _viewVertical = Root.Q<ScrollView>("timeline-vertical-view");
            
            _container = _view.Q<VisualElement>("timeline-container");
            _containerHorizontal = _viewHorizontal.Q<VisualElement>("timeline-horizontal-container");
            _containerVertical = _viewVertical.Q<VisualElement>("timeline-vertical-container");
            
            _containerContent = _container.Q<VisualElement>("timeline-container-content");
            _containerInput = _container.Q<VisualElement>("timeline-container-input");
            _containerHorizontalContent = _containerHorizontal.Q<VisualElement>("timeline-horizontal-container-content");
            _containerHorizontalInput = _containerHorizontal.Q<VisualElement>("timeline-horizontal-container-input");
            _containerVerticalContent = _containerVertical.Q<VisualElement>("timeline-vertical-container-content");
            _containerVerticalInput = _containerVertical.Q<VisualElement>("timeline-vertical-container-input");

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

        private void OnDown(PointerDownEvent e, ScrollViewType type)
        {
            if (_activeView != ScrollViewType.None) return;
            _activeView = type;

            _startPosition = e.localPosition.ToFloat2();
            Debug.Log($"{nameof(OnDown)} type={type} start={_startPosition}");
        }
        private void OnMove(PointerMoveEvent e, ScrollViewType type)
        {
            if (_activeView == ScrollViewType.None || _activeView != type) return;

            var position = e.localPosition.ToFloat2();
            var diffPosition = position - _startPosition;
            Debug.Log($"{nameof(OnMove)} type={type} diff={diffPosition}");
        }
        private void OnUp(PointerUpEvent e, ScrollViewType type)
        {
            if (_activeView != type) return;
            _activeView = ScrollViewType.None;
            var position = e.localPosition.ToFloat2();
            var click = UtilsMath.Approximately(position, _startPosition);
            Debug.Log($"{nameof(OnUp)} type={type} click={click}");
        }

        #endregion

        #region Scroll Events
        
        private void View_OnScrollerHorizontal()
        {
            Debug.Log($"{nameof(View_OnScrollerHorizontal)} {_view.horizontalScroller.value}");

            _viewHorizontal.horizontalScroller.value = _view.horizontalScroller.value;
        }
        private void View_OnScrollerVertical()
        {
            Debug.Log($"{nameof(View_OnScrollerVertical)} {_view.verticalScroller.value}");
            
            _viewVertical.verticalScroller.value = _view.verticalScroller.value;
        }
        private void ViewHorizontal_OnScrollerHorizontal()
        {
            Debug.Log($"{nameof(ViewHorizontal_OnScrollerHorizontal)} {_viewHorizontal.horizontalScroller.value}");

            _view.horizontalScroller.value = _viewHorizontal.horizontalScroller.value;
        }
        private void ViewVertical_OnScrollerVertical()
        {
            Debug.Log($"{nameof(ViewVertical_OnScrollerVertical)} {_viewVertical.verticalScroller.value}");

            _view.verticalScroller.value = _viewVertical.verticalScroller.value;
        }
        
        #endregion
    }
}