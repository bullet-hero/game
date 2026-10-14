using System;
using System.Collections.Generic;
using BH.Services.Root.Services;
using BH.Services.Shared.Achievements;
using BH.Shared.Localization;
using SimpleUITK;
using UniRx;
using UnityEngine.UIElements;
using VContainer.Unity;

namespace BH.Services.Root.ViewsUnmanaged
{
    // Only where no platform mirror draws its own banner (AchievementsService.MirrorActive). Unlocks queue,
    // one banner each; the fade is the stylesheet's. IInitializable, not adopted (DangerousActionView's reason).

    /// <summary> Announces each achievement as it unlocks. </summary>
    public class AchievementToastView : View, IInitializable
    {
        private const string ShownClass = "achievement-toast--shown";
        private const long HoldMs = 3000;
        private const long FadeMs = 600;

        private readonly AchievementsService _achievements;
        private readonly AchievementIconSet _icons;
        private readonly ILocalizedText _text;

        private readonly VisualElement _icon;
        private readonly Label _title;
        private readonly Label _name;

        private readonly Queue<AchievementDefinition> _queue = new();
        private IDisposable _subscription;
        private IVisualElementScheduledItem _next;
        private bool _showing;

        public AchievementToastView(AchievementsService achievements, AchievementIconSet icons, ILocalizedText text,
            VisualElement root) : base(root)
        {
            _achievements = achievements;
            _icons = icons;
            _text = text;

            _icon = Root.Q<VisualElement>("achievement-toast-icon");
            _title = Root.Q<Label>("achievement-toast-title");
            _name = Root.Q<Label>("achievement-toast-name");
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            _subscription = _achievements.Unlocked.Subscribe(OnUnlocked);
        }

        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _subscription?.Dispose();
            _next?.Pause();
        }

        private void OnUnlocked(AchievementDefinition definition)
        {
            if (definition == null || _achievements.MirrorActive) return;

            _queue.Enqueue(definition);
            if (!_showing) ShowNext();
        }

        private void ShowNext()
        {
            if (_queue.Count == 0)
            {
                _showing = false;
                return;
            }

            _showing = true;
            var definition = _queue.Dequeue();

            _icons.TryGet(definition.Id, out var sprite);
            _icon.style.backgroundImage = sprite != null
                ? new StyleBackground(Background.FromSprite(sprite))
                : new StyleBackground(StyleKeyword.None);
            _title.text = _text.Get(AchievementKeys.Toast);
            _name.text = _text.Get(definition.NameKey);

            Root.AddToClassList(ShownClass);
            _next?.Pause();
            _next = Root.schedule.Execute(() =>
            {
                Root.RemoveFromClassList(ShownClass);
                _next = Root.schedule.Execute(ShowNext).StartingIn(FadeMs);
            }).StartingIn(HoldMs);
        }
    }
}
