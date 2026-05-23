using BH.Services.Shared.Avatar;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Test
{
    public class TestAvatar : MonoBehaviour
    {
        [SerializeField] private float _speed = 0.1f;
        [SerializeField] private AvatarView.AvatarData avatarData;
        [SerializeField] private AvatarView avatarView;

        private InputAction _move;

        private void OnEnable()
        {
            _move = InputSystem.actions.FindAction("Move");
        }
        private void Update()
        {
            avatarView.UpdateAvatar(avatarData);
            
            var direction = _move.ReadValue<Vector2>().normalized;
            avatarView.root.position += new Vector3(direction.x * _speed, direction.y * _speed, 0f);
        }
    }
}