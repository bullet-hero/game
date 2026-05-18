using VContainer.Unity;

namespace Services.Utils
{
    public abstract class LifetimeStartScope : LifetimeScope
    {
        private void Start()
        {
            Build();
        }
        private void OnValidate()
        {
            if (autoRun)
            {
                autoRun = false;
#if UNITY_EDITOR
                UnityEditor.EditorUtility.SetDirty(this);
#endif
            }
        }
    }
}