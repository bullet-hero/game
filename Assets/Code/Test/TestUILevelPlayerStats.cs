using System;
using BH.Shared;
using LightSide;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.UI;

namespace Test
{
    public class TestUILevelPlayerStats : MonoBehaviour
    {
        public Vector2 timeBounds = new(0f, 180f);
        public UniTextBase text;
        public Slider timeline;
        public Slider speed;
        public Toggle play;
        public TestLevelPlayer levelPlayer;

        private FpsCounter _fpsCounter;
        
        private void OnEnable()
        {
            _fpsCounter = new FpsCounter();
            timeline.onValueChanged.AddListener(OnTimelineChanged);
            speed.onValueChanged.AddListener(OnSpeedChanged);
            play.onValueChanged.AddListener(OnPlayChanged);
        }
        private void OnDisable()
        {
            timeline.onValueChanged.RemoveListener(OnTimelineChanged);
            speed.onValueChanged.RemoveListener(OnSpeedChanged);
            play.onValueChanged.RemoveListener(OnPlayChanged);
        }

        private void OnTimelineChanged(float value)
        {
            levelPlayer.timeCounter = math.lerp(timeBounds.x, timeBounds.y, value);
        }
        private void OnSpeedChanged(float value)
        {
            levelPlayer.speedModifier = value;
        }
        private void OnPlayChanged(bool value)
        {
            levelPlayer.play = value;
        }
        
        private void Update()
        {
            _fpsCounter.Update();
            text.Text = $"Stats\n" +
                        $"FPS: {_fpsCounter.FPS}\n" +
                        $"Time: {levelPlayer.timeCounter}\n" +
                        $"Frame: {levelPlayer.frameCounter}\n" +
                        $"Play: {levelPlayer.play}\n" +
                        $"Speed: {levelPlayer.speedModifier}\n" +
                        $"Initialized: {levelPlayer.initialized}";
            
            var t = math.unlerp(timeBounds.x, timeBounds.y, levelPlayer.timeCounter);
            t = math.clamp(t, 0.0f, 1.0f);
            timeline.SetValueWithoutNotify(t);
            
            speed.SetValueWithoutNotify(levelPlayer.speedModifier);
            play.SetIsOnWithoutNotify(levelPlayer.play);
        }
    }
}