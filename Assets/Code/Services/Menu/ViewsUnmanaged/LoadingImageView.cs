using BH.Core.Utils;
using BH.Shared.Utils;
using SimpleUITK;
using UnityEngine;
using UnityEngine.UIElements;
using VContainer.Unity;

namespace BH.Services.Menu.ViewsUnmanaged
{
    public class LoadingImageView : View, ITickable
    {
        private readonly VisualElement _circle1;
        private readonly VisualElement _circle2;
        private readonly VisualElement _circle3;
        
        public LoadingImageView(VisualElement root) : base(root, ManagedMode.View)
        {
            _circle1 = root.Q<VisualElement>("circle1");
            _circle2 = root.Q<VisualElement>("circle2");
            _circle3 = root.Q<VisualElement>("circle3");
        }

        protected override void ShowImpl()
        {
            base.ShowImpl();
        }
        protected override void HideImpl()
        {
            base.HideImpl();
            _circle1.style.opacity = 1f;
            _circle2.style.opacity = 1f;
            _circle3.style.opacity = 1f;
        }

        public void Tick()
        {
            if (IsVisible)
                Step(Time.time);
        }
        private void Step(float time)
        {
            const float offsetTime = 0.25f;
            const float multiplierTime = 2f;
            _circle1.style.opacity = UtilsMath.PingPong01((time + 2f * offsetTime) * multiplierTime);
            _circle2.style.opacity = UtilsMath.PingPong01((time + 1f * offsetTime) * multiplierTime);
            _circle3.style.opacity = UtilsMath.PingPong01((time + 0f * offsetTime) * multiplierTime);
        }
    }
}