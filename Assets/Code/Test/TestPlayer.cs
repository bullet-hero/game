using BH.Player;
using Core.Models;
using UnityEngine;

namespace Test
{
    public class TestPlayer : MonoBehaviour
    {
        public bool play = true;
        public float timeCounter;
        
        private LevelPlayer _levelPlayer;

        private void OnEnable()
        {
            var instance = new LevelInstance();
            _levelPlayer = new LevelPlayer(instance);
        }
        private void OnDisable()
        {
            _levelPlayer.Dispose();
            _levelPlayer = null;
        }
        private void Update()
        {
            _levelPlayer.Simulate(timeCounter);
            if (play) timeCounter += Time.deltaTime;
        }
    }
}