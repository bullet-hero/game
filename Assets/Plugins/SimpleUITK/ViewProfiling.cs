using System;

namespace SimpleUITK
{
    /// <summary> The lifecycle points a view can be measured at. </summary>
    public enum ViewStage
    {
        Initialize = 0,
        Show = 1,
        Hide = 2,
        Dispose = 3,
    }

    // THE PLUGIN REACHES UP RATHER THAN BEING CALLED DOWN INTO, exactly as `Specifics.Steam` and
    // `Specifics.Android` do in this project. `BulletHeroUI.asmdef` references nothing at all, so
    // nothing here can see `BH.Shared.Profiling` - and it should not: a vendored UI plugin has no
    // business depending on a game's layers. So it offers two callbacks, and whoever wants views
    // measured fills them in (`Services.Shared`'s ViewProfilingBridge).
    //
    // NULL IS THE ORDINARY STATE. Nothing fills these in a release build, so the whole cost of the
    // feature there is one null check per show - and `ViewName` (a `GetType().Name`) is not even
    // reached until something is listening.

    /// <summary> Optional instrumentation hooks for view lifecycle stages. Both null unless
    /// something installs them. </summary>
    public static class ViewProfiling
    {
        /// <summary> Called as a stage starts, with the view's type name. </summary>
        public static Action<string, ViewStage> Began;

        /// <summary> Called as that same stage ends. Always paired with <see cref="Began"/>. </summary>
        public static Action<string, ViewStage> Ended;
    }

    // A STRUCT, AND `using` RATHER THAN A PAIR OF CALLS, for the reason the game's own profiling
    // header gives: an early return or a throw inside ShowImpl would otherwise leave the marker
    // open for the rest of the session. Being a struct it allocates nothing, so the `using` costs
    // nothing beyond the null check when no hook is installed.

    /// <summary> Reports one view lifecycle stage to <see cref="ViewProfiling"/> for as long as it lives. </summary>
    internal readonly struct StageScope : IDisposable
    {
        private readonly string _name;
        private readonly ViewStage _stage;

        public StageScope(View view, ViewStage stage)
        {
            _stage = stage;

            var began = ViewProfiling.Began;
            if (began == null)
            {
                _name = null;
                return;
            }

            _name = view.ViewName;
            began(_name, stage);
        }

        public void Dispose()
        {
            // Null means the stage was never opened - whatever happened to the hooks in between,
            // this scope must not report an end it did not begin.
            if (_name == null) return;

            ViewProfiling.Ended?.Invoke(_name, _stage);
        }
    }
}
