using System;
using Unity.Mathematics;
using UnityEngine;

namespace Test
{
    public class TestPlayer : MonoBehaviour
    {
        [SerializeField] private TestLevelPlayer _levelPlayer;
        [SerializeField] private float _radius = 0.5f;
        [SerializeField] private SpriteRenderer _spriteRenderer;
        [SerializeField] private Color _enabledColor = Color.green;
        [SerializeField] private Color _disabledColor = Color.red;

        public float2 GetPosition()
        {
            var pos = transform.position;
            return new float2(pos.x, pos.y);
        }
        public float GetRadius() => _radius;

        private void Update()
        {
            var isCollided = _levelPlayer.LevelPlayer.OverlapDetectionProvider.IsCollided;
            _spriteRenderer.color = isCollided ? _enabledColor : _disabledColor;
            _levelPlayer.LevelPlayer.OverlapDetectionProvider.UpdateOverlap(GetPosition(), _radius);
        }
    }
}