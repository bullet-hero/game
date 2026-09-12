using System;
using System.Globalization;
using System.Text;
using BH.GamePlayer.Bots.Reflex.Models;
using Unity.Mathematics;

namespace BH.Services.Game.Tests
{
    // EVERY NUMBER A REPORT PRINTS IS EITHER READ BY A PERSON OR DIFFED AGAINST ANOTHER BUILD, so
    // none of them may be formatted by whatever locale the machine runs. A Russian editor writes the
    // decimal point as a comma and spells infinity as a localized WORD, which breaks the tick
    // strip's columns and makes every float in it ungreppable - and it makes the same run print
    // differently on two machines, which is the one thing a corpus report may never do.
    //
    // Pinned around the FORMATTERS and not for the whole fixture: the culture is thread state, and a
    // test that quietly changed it for everything it ran would be exercising a configuration the game
    // never has.

    /// <summary> Formats one report under the invariant culture, restoring the previous one. </summary>
    internal readonly struct BotReportCulture : IDisposable
    {
        private readonly CultureInfo _previous;

        private BotReportCulture(CultureInfo previous) => _previous = previous;

        public static BotReportCulture Invariant()
        {
            var previous = CultureInfo.CurrentCulture;
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            return new BotReportCulture(previous);
        }

        public void Dispose() => CultureInfo.CurrentCulture = _previous;
    }

    // WHAT A FAILED CORPUS RUN HAS TO HAND BACK, given that nobody watched it happen.
    //
    // The moment of the hit is not enough on its own. Every failure this bot has produced so far was
    // a decision made a beat EARLIER - a horizon that was still cold, a target picked across a band
    // that had not closed yet, a dash spent on reach that should have been spent on time - and the
    // frame it finally lands on says nothing about which. So the run keeps a rolling window of the
    // ticks before it and prints them as a strip.
    //
    // It is a RING of blittable structs, filled every tick and never grown: the run is thousands of
    // ticks long and a growing list of them would be the most expensive thing in the loop. Only the
    // tail is ever formatted, and only on the path that is about to fail anyway.
    //
    // The aggregates on the other hand are printed WHETHER OR NOT the case passes, because a case
    // that passes while the bot was never warm, or while collision was off, has not tested anything -
    // and that is invisible in a green line.

    /// <summary>
    /// A rolling window of the bot's per-tick decisions, plus the totals for the whole run.
    /// </summary>
    public sealed class BotRunTrace
    {
        /// <summary> Ticks kept. 240 is four seconds at the fixed step - long enough to hold the whole
        /// approach to a hit, short enough to read. </summary>
        public const int Capacity = 240;

        /// <summary> Ticks printed on a failure. </summary>
        public const int Tail = 60;

        private readonly BotTick[] _ring = new BotTick[Capacity];
        private int _head;

        public int Ticks { get; private set; }

        public int WarmTicks { get; private set; }
        public int NegativeTicks { get; private set; }
        public int CollisionTicks { get; private set; }
        public int StillTicks { get; private set; }

        public float MinClearance { get; private set; } = float.MaxValue;

        // A PERCENTAGE CANNOT TELL "OFTEN, BRIEFLY" FROM "ONCE, FOR TEN SECONDS", and those are two
        // different defects with two different fixes. A bot that clips a hazard every few seconds is
        // steering badly; a bot that is inside something for hundreds of consecutive ticks is STUCK
        // - the field saturates onto its own floor inside a large collider, every reachable cell
        // ties, and the escape is a blind drift that can as easily walk deeper. The second shows up
        // in a report as a run of hits by ONE object at the damage timeout's own cadence, which is
        // what the hit list already prints; this is the same fact as one number.

        /// <summary> Longest unbroken run of ticks whose chosen cell was lethal. </summary>
        public int LongestNegativeRun { get; private set; }

        private int _negativeRun;
        public float Distance { get; private set; }

        public int DashesReach { get; private set; }
        public int DashesEscape { get; private set; }
        public int DashesTime { get; private set; }

        public double MaxBuildMs { get; private set; }
        public double SumBuildMs { get; private set; }
        public double MaxDecideMs { get; private set; }
        public double MaxRasterizeMs { get; private set; }
        public double SumRasterizeMs { get; private set; }

        // THE NUMBER TO COMPARE TWO BUILDS ON. Milliseconds cannot do it: measured in a background
        // Editor, this job's per-tick maximum tripled under a change that can only skip work, because
        // an unfocused Unity is throttled and the max then reports the OS scheduler. These are a
        // function of the level, the seed and the tick, so they are identical across machines and
        // across runs - and the solve count is what the milliseconds are made of.
        public long MaxRasterCells { get; private set; }
        public long SumRasterCells { get; private set; }
        public long MaxRasterSolves { get; private set; }
        public long SumRasterSolves { get; private set; }
        public long MaxRasterShapes { get; private set; }
        public long MaxRasterRetries { get; private set; }
        public long SumRasterRetries { get; private set; }
        public long MaxRasterScheduled { get; private set; }

        // WHICH TICK THE MAXIMUM WAS, AND WHAT THE MAXIMUM IS ONCE THE FIRST SECOND IS EXCLUDED.
        // Every explanation for the rasterizer's twenty milliseconds was refuted by counting - the
        // work, the dispatch and the contention are all small - which leaves the one thing a MAXIMUM
        // hides by construction: a single tick. A managed job pays for its first execution (the
        // delegate is compiled then), and one warm-up spike owns the maximum for the whole run.
        //
        // WarmMax is the number the frame budget is actually about: what it costs while playing.
        public int MaxRasterizeTick { get; private set; }
        public double WarmMaxRasterizeMs { get; private set; }
        public int MaxBuildTick { get; private set; }
        public double WarmMaxBuildMs { get; private set; }
        public int MaxDecideTick { get; private set; }
        public double WarmMaxDecideMs { get; private set; }

        /// <summary> Ticks ignored by the Warm maxima - a second at the capture rate. </summary>
        public const int WarmUpTicks = 60;

        // INDEPENDENT MAXIMA CANNOT BE COMPARED WITH EACH OTHER, and four hypotheses were spent
        // before that was the answer. "The worst tick does 7686 cells and takes 22 ms" was never a
        // fact: the busiest tick and the slowest tick are two different ticks, and only the work
        // sampled AT the slow one says what that tick was doing.
        public long PeakCells { get; private set; }
        public long PeakSolves { get; private set; }
        public long PeakShapes { get; private set; }
        public long PeakScheduled { get; private set; }
        public long PeakRetries { get; private set; }
        public double MaxProbeMs { get; private set; }
        public double SumProbeMs { get; private set; }

        /// <summary> How often the exact narrowphase had to overrule the grid - the honest measure of
        /// how coarse the grid is for this level. </summary>
        public int DeflectedTicks { get; private set; }
        public int ProbePoints { get; private set; }

        // A FINGERPRINT OF THE RUN, for the one question a single run cannot answer: are two runs of
        // the same build even the same run? A corpus outcome is a chaotic function of its early
        // frames, so comparing final percentages tells you nothing about WHERE two runs diverged -
        // and until that is known, every conclusion drawn from a pair of them is guesswork.
        //
        // Positions at fixed ticks, printed always. Identical prefixes and a different ending mean the
        // divergence is late; a different first checkpoint means it is in the first second.
        private static readonly int[] Checkpoints = { 60, 120, 300, 600, 1200, 2400 };
        private readonly float2[] _fingerprint = new float2[Checkpoints.Length];

        public int MinHorizon { get; private set; } = int.MaxValue;

        /// <summary> Widest camera seen, and the grid laid over it - what decides whether the field can
        /// resolve a bullet at all. </summary>
        public float2 WidestCamera { get; private set; }
        public int2 Resolution { get; private set; }
        public float AvatarRadius { get; private set; }

        private float2 _previousPosition;
        private bool _hasPrevious;

        public int Dashes => DashesReach + DashesEscape + DashesTime;

        public void Record(int frame, float timeLevel, float2 position, bool collision,
            in ReflexDecision decision, int horizon, bool warm, double buildMs, double rasterizeMs,
            double decideMs, double probeMs, int probePoints,
            float2 camera, int2 resolution, float avatarRadius,
            long rasterCells = 0L, long rasterSolves = 0L, long rasterShapes = 0L,
            long rasterRetries = 0L, long rasterScheduled = 0L)
        {
            _ring[_head] = new BotTick(frame, timeLevel, position, decision, horizon, warm);
            _head = (_head + 1) % Capacity;
            Ticks++;

            if (warm) WarmTicks++;
            if (collision) CollisionTicks++;
            if (decision.Valid && decision.Clearance < 0f)
            {
                NegativeTicks++;
                _negativeRun++;
                LongestNegativeRun = math.max(LongestNegativeRun, _negativeRun);
            }
            else _negativeRun = 0;

            if (decision.Valid && math.lengthsq(decision.Direction) <= math.EPSILON) StillTicks++;
            if (decision.Valid) MinClearance = math.min(MinClearance, decision.Clearance);

            if (horizon < MinHorizon) MinHorizon = horizon;
            if (camera.x > WidestCamera.x) WidestCamera = camera;
            Resolution = resolution;
            if (avatarRadius > AvatarRadius) AvatarRadius = avatarRadius;

            switch (decision.DashReason)
            {
                case ReflexDashReason.Reach: DashesReach++; break;
                case ReflexDashReason.Escape: DashesEscape++; break;
                case ReflexDashReason.Time: DashesTime++; break;
            }

            if (buildMs > MaxBuildMs) { MaxBuildMs = buildMs; MaxBuildTick = Ticks; }
            SumBuildMs += buildMs;
            if (rasterizeMs > MaxRasterizeMs)
            {
                MaxRasterizeMs = rasterizeMs;
                MaxRasterizeTick = Ticks;
                PeakCells = rasterCells;
                PeakSolves = rasterSolves;
                PeakShapes = rasterShapes;
                PeakScheduled = rasterScheduled;
                PeakRetries = rasterRetries;
            }
            SumRasterizeMs += rasterizeMs;

            if (Ticks > WarmUpTicks)
            {
                if (buildMs > WarmMaxBuildMs) WarmMaxBuildMs = buildMs;
                if (rasterizeMs > WarmMaxRasterizeMs) WarmMaxRasterizeMs = rasterizeMs;
                if (decideMs > WarmMaxDecideMs) WarmMaxDecideMs = decideMs;
            }
            if (rasterCells > MaxRasterCells) MaxRasterCells = rasterCells;
            SumRasterCells += rasterCells;
            if (rasterSolves > MaxRasterSolves) MaxRasterSolves = rasterSolves;
            SumRasterSolves += rasterSolves;
            if (rasterShapes > MaxRasterShapes) MaxRasterShapes = rasterShapes;
            if (rasterRetries > MaxRasterRetries) MaxRasterRetries = rasterRetries;
            SumRasterRetries += rasterRetries;
            if (rasterScheduled > MaxRasterScheduled) MaxRasterScheduled = rasterScheduled;
            if (decideMs > MaxDecideMs) { MaxDecideMs = decideMs; MaxDecideTick = Ticks; }
            if (probeMs > MaxProbeMs) MaxProbeMs = probeMs;
            SumProbeMs += probeMs;
            if (probePoints > ProbePoints) ProbePoints = probePoints;
            if (decision.Deflected) DeflectedTicks++;

            for (var i = 0; i < Checkpoints.Length; i++)
                if (Ticks == Checkpoints[i]) _fingerprint[i] = position;

            if (_hasPrevious) Distance += math.distance(position, _previousPosition);
            _previousPosition = position;
            _hasPrevious = true;
        }

        /// <summary> The last <see cref="Tail"/> ticks, oldest first, one line each. </summary>
        public string FormatTail(int count = Tail)
        {
            using var culture = BotReportCulture.Invariant();

            var kept = math.min(math.min(count, Capacity), Ticks);
            if (kept <= 0) return "  (no ticks recorded)";

            var text = new StringBuilder();
            text.AppendLine(
                "  frame     time  position          target            direction     clr    impact  dash    horizon  safe  best");

            for (var i = kept; i > 0; i--)
            {
                var index = (_head - i + Capacity * 2) % Capacity;
                text.AppendLine(_ring[index].Format());
            }

            return text.ToString().TrimEnd();
        }

        /// <summary> One block of totals, printed whether the case passed or failed. </summary>
        public string FormatSummary(float step)
        {
            using var culture = BotReportCulture.Invariant();

            if (Ticks == 0) return "  (no ticks recorded)";

            var text = new StringBuilder();
            text.AppendLine($"  ticks       {Ticks} ({Ticks * step:0.0} s of level time)");
            text.AppendLine($"  travelled   {Distance:0.0} world units " +
                            $"({(float)StillTicks / Ticks * 100f:0.0}% of ticks standing still)");
            text.AppendLine($"  clearance   min {MinClearance:0.000}, " +
                            $"negative on {(float)NegativeTicks / Ticks * 100f:0.0}% of ticks, " +
                            $"longest run {LongestNegativeRun} ticks ({LongestNegativeRun * step:0.00} s) " +
                            "- A LONG RUN IS BEING STUCK, NOT BEING UNLUCKY");
            text.AppendLine($"  horizon     warm on {(float)WarmTicks / Ticks * 100f:0.0}% of ticks, " +
                            $"shallowest {MinHorizon} slots");
            text.AppendLine($"  dashes      {Dashes} " +
                            $"(reach {DashesReach}, escape {DashesEscape}, time {DashesTime})");
            text.AppendLine($"  collision   live on {(float)CollisionTicks / Ticks * 100f:0.0}% of ticks");

            var print = new StringBuilder("  fingerprint");
            for (var i = 0; i < Checkpoints.Length; i++)
            {
                if (Ticks < Checkpoints[i]) break;
                print.Append($" @{Checkpoints[i]}({_fingerprint[i].x:0.000},{_fingerprint[i].y:0.000})");
            }

            text.AppendLine(print.ToString());
            text.AppendLine($"  narrowphase {ProbePoints} points, overruled the grid on " +
                            $"{(float)DeflectedTicks / Ticks * 100f:0.0}% of ticks");

            // The number that decides whether any of the rest is answerable: a cell many times wider
            // than the avatar cannot hold the information the bot is asking the field for.
            var cell = math.abs(WidestCamera) / math.max((float2)Resolution, 1f);
            text.AppendLine($"  grid        {Resolution.x}x{Resolution.y} over a camera up to " +
                            $"{WidestCamera.x:0.0}x{WidestCamera.y:0.0} -> cell {cell.x:0.00}x{cell.y:0.00}, " +
                            $"i.e. {math.max(cell.x, cell.y) / math.max(AvatarRadius, 1e-4f):0.0}x " +
                            "the avatar radius");
            text.AppendLine($"  work        raster cells max {MaxRasterCells} / mean " +
                            $"{SumRasterCells / math.max(Ticks, 1)}, solves max {MaxRasterSolves} " +
                            $"/ mean {SumRasterSolves / math.max(Ticks, 1)} " +
                            "- DETERMINISTIC, compare builds on these");
            text.AppendLine($"  dispatch    shapes max {MaxRasterShapes}, scheduled max " +
                            $"{MaxRasterScheduled}, CAS retries max {MaxRasterRetries} / mean " +
                            $"{SumRasterRetries / math.max(Ticks, 1)}");
            text.AppendLine($"  warm cost   build {WarmMaxBuildMs:0.00}, raster " +
                            $"{WarmMaxRasterizeMs:0.00}, decide {WarmMaxDecideMs:0.00} ms max after " +
                            $"tick {WarmUpTicks} - THE FRAME BUDGET IS ABOUT THIS ONE");
            text.AppendLine($"  peaks at    build tick {MaxBuildTick}, raster tick " +
                            $"{MaxRasterizeTick}, decide tick {MaxDecideTick} of {Ticks}");
            text.AppendLine($"  at the peak cells {PeakCells}, solves {PeakSolves}, shapes " +
                            $"{PeakShapes}, scheduled {PeakScheduled}, retries {PeakRetries} " +
                            "- WHAT THE SLOWEST TICK WAS ACTUALLY DOING");
            text.Append($"  cost        build max {MaxBuildMs:0.00} / mean {SumBuildMs / Ticks:0.00} ms, " +
                        $"raster max {MaxRasterizeMs:0.00} / mean {SumRasterizeMs / Ticks:0.00} ms, " +
                        $"decide max {MaxDecideMs:0.00} ms, " +
                        $"probe max {MaxProbeMs:0.00} / mean {SumProbeMs / Ticks:0.00} ms");
            return text.ToString();
        }

        /// <summary> Whatever about this run makes its verdict worth doubting. </summary>
        public string FormatWarnings()
        {
            if (Ticks == 0) return null;

            var text = new StringBuilder();
            if (CollisionTicks == 0)
                text.AppendLine("  WARNING collision was never live - this case cannot detect a regression");
            if (WarmTicks * 4 < Ticks * 3)
                text.AppendLine("  WARNING the horizon was cold for over a quarter of the run - " +
                                "the bot was steering half blind, and the machine is the likely reason");
            if (Dashes == 0)
                text.AppendLine("  NOTE the bot never dashed");
            return text.Length == 0 ? null : text.ToString().TrimEnd();
        }

        // Blittable and small on purpose - one of these is written every tick of a run thousands of
        // ticks long, and the whole point of a ring is that the loop allocates nothing.

        /// <summary> One tick's worth of what the bot decided and where it stood. </summary>
        private readonly struct BotTick
        {
            private readonly int _frame;
            private readonly float _timeLevel;
            private readonly float2 _position;
            private readonly float2 _target;
            private readonly float2 _direction;
            private readonly float _clearance;
            private readonly float _secondsToImpact;
            private readonly ReflexDashReason _dash;
            private readonly bool _dashPressed;
            private readonly bool _valid;
            private readonly bool _deflected;
            private readonly int _horizon;
            private readonly bool _warm;
            private readonly int _safeCells;
            private readonly float _bestAnywhere;

            public BotTick(int frame, float timeLevel, float2 position, in ReflexDecision decision,
                int horizon, bool warm)
            {
                _frame = frame;
                _timeLevel = timeLevel;
                _position = position;
                _target = decision.Target;
                _direction = decision.Direction;
                _clearance = decision.Clearance;
                _secondsToImpact = decision.SecondsToImpact;
                _dash = decision.DashReason;
                _dashPressed = decision.DashPressed;
                _valid = decision.Valid;
                _deflected = decision.Deflected;
                _horizon = horizon;
                _warm = warm;
                _safeCells = decision.SafeCells;
                _bestAnywhere = decision.BestAnywhere;
            }

            public string Format()
            {
                if (!_valid)
                    return $"  {_frame,6} {_timeLevel,8:0.00}  " +
                           $"({_position.x,6:0.00},{_position.y,6:0.00})  " +
                           "-- no decision --";

                var impact = float.IsPositiveInfinity(_secondsToImpact) ? "     -" :
                    $"{_secondsToImpact,6:0.000}";
                var dash = _dashPressed ? _dash.ToString() : _deflected ? "deflect" : "-";

                return $"  {_frame,6} {_timeLevel,8:0.00}  " +
                       $"({_position.x,6:0.00},{_position.y,6:0.00})  " +
                       $"({_target.x,6:0.00},{_target.y,6:0.00})  " +
                       $"({_direction.x,5:0.00},{_direction.y,5:0.00})  " +
                       $"{_clearance,6:0.00} {impact}  {dash,-6}  {_horizon,2}{(_warm ? " W" : " -")}" +
                       $"  {_safeCells,4} {_bestAnywhere,5:0.0}";
            }
        }
    }
}
