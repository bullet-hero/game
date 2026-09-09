using System.Collections.Generic;
using System.Threading;
using BH.Shared.Async;
using Cysharp.Threading.Tasks;
using NUnit.Framework;

namespace BH.Shared.Tests
{
    // FIVE COPIES OF ONE CLASS, DIFFERING ONLY IN HOW MANY ARGUMENTS THEY FORWARD. `AsyncRunner` and
    // `AsyncRunner<T1..T4>` are the same twenty lines written five times, so the defect available
    // here is not a design mistake but a transcription one - an arity that forwards `arg1` where it
    // meant `arg2`, or one whose `CallAsync` forgot to replace the token source and therefore hands
    // every later run a token that is already cancelled.
    //
    // `AsyncRunnerTests` covers the BEHAVIOUR through the one-argument overload and explains why
    // this type is not a re-entrancy guard; that reasoning is not repeated here. What this file adds
    // is that the other four say the same thing, plus the one property only a multi-argument
    // overload can get wrong: every argument arrives, in order, at the position it was passed in.
    //
    // Nothing here awaits on the test thread. The bodies park on a `UniTaskCompletionSource` the
    // test releases by hand, which is what makes a runner's synchronous half - "the body starts
    // before CallAsync returns" - checkable at all, and what keeps these out of the blocking forms
    // `AsyncDisciplineTests` bans.

    /// <summary> The five AsyncRunner arities agree: the body starts synchronously, a second call
    /// cancels the first's token and starts another, and every argument arrives in its own place. </summary>
    public class AsyncRunnerArityTests
    {
        /// <summary> One run's parked body: the token it was handed and the gate releasing it. </summary>
        private sealed class Run
        {
            public readonly UniTaskCompletionSource Gate = new();
            public CancellationToken Token;
            public object[] Arguments;
        }

        private static void AssertStartedAndCancelsTheFirst(List<Run> runs, string arity)
        {
            Assert.AreEqual(1, runs.Count, $"{arity}: the body did not start synchronously");
            Assert.IsFalse(runs[0].Token.IsCancellationRequested, $"{arity}: the first run started cancelled");
        }

        private static void AssertSecondCallReplacedTheToken(List<Run> runs, string arity)
        {
            Assert.AreEqual(2, runs.Count, $"{arity}: the second call started no body");
            Assert.IsTrue(runs[0].Token.IsCancellationRequested,
                $"{arity}: the first run's token survived a second call");
            Assert.IsFalse(runs[1].Token.IsCancellationRequested,
                $"{arity}: the second run was handed the cancelled token - CallAsync did not replace the source");
        }

        private static void Release(List<Run> runs)
        {
            foreach (var run in runs) run.Gate.TrySetResult();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TheArgumentlessRunner_StartsSynchronouslyAndReplacesItsToken()
        {
            var runs = new List<Run>();

            using var runner = new AsyncRunner(async token =>
            {
                var run = new Run { Token = token, Arguments = System.Array.Empty<object>() };
                runs.Add(run);
                await run.Gate.Task;
            });

            runner.CallAsync();
            AssertStartedAndCancelsTheFirst(runs, "AsyncRunner");

            runner.CallAsync();
            AssertSecondCallReplacedTheToken(runs, "AsyncRunner");

            Release(runs);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TheOneArgumentRunner_ForwardsItsArgument()
        {
            var runs = new List<Run>();

            using var runner = new AsyncRunner<string>(async (a, token) =>
            {
                var run = new Run { Token = token, Arguments = new object[] { a } };
                runs.Add(run);
                await run.Gate.Task;
            });

            runner.CallAsync("one");
            AssertStartedAndCancelsTheFirst(runs, "AsyncRunner<T1>");
            CollectionAssert.AreEqual(new object[] { "one" }, runs[0].Arguments);

            runner.CallAsync("two");
            AssertSecondCallReplacedTheToken(runs, "AsyncRunner<T1>");
            CollectionAssert.AreEqual(new object[] { "two" }, runs[1].Arguments);

            Release(runs);
        }

        // From here on the arguments are DISTINCT VALUES OF DISTINCT MEANING on purpose: an overload
        // that forwards the same one twice, or swaps two, is invisible against a call site passing
        // the same thing to both.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TheTwoArgumentRunner_ForwardsBothInOrder()
        {
            var runs = new List<Run>();

            using var runner = new AsyncRunner<string, int>(async (a, b, token) =>
            {
                var run = new Run { Token = token, Arguments = new object[] { a, b } };
                runs.Add(run);
                await run.Gate.Task;
            });

            runner.CallAsync("a", 1);
            AssertStartedAndCancelsTheFirst(runs, "AsyncRunner<T1,T2>");
            CollectionAssert.AreEqual(new object[] { "a", 1 }, runs[0].Arguments);

            runner.CallAsync("b", 2);
            AssertSecondCallReplacedTheToken(runs, "AsyncRunner<T1,T2>");
            CollectionAssert.AreEqual(new object[] { "b", 2 }, runs[1].Arguments);

            Release(runs);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TheThreeArgumentRunner_ForwardsAllThreeInOrder()
        {
            var runs = new List<Run>();

            using var runner = new AsyncRunner<string, int, bool>(async (a, b, c, token) =>
            {
                var run = new Run { Token = token, Arguments = new object[] { a, b, c } };
                runs.Add(run);
                await run.Gate.Task;
            });

            runner.CallAsync("a", 1, true);
            AssertStartedAndCancelsTheFirst(runs, "AsyncRunner<T1,T2,T3>");
            CollectionAssert.AreEqual(new object[] { "a", 1, true }, runs[0].Arguments);

            runner.CallAsync("b", 2, false);
            AssertSecondCallReplacedTheToken(runs, "AsyncRunner<T1,T2,T3>");
            CollectionAssert.AreEqual(new object[] { "b", 2, false }, runs[1].Arguments);

            Release(runs);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TheFourArgumentRunner_ForwardsAllFourInOrder()
        {
            var runs = new List<Run>();

            using var runner = new AsyncRunner<string, int, bool, float>(async (a, b, c, d, token) =>
            {
                var run = new Run { Token = token, Arguments = new object[] { a, b, c, d } };
                runs.Add(run);
                await run.Gate.Task;
            });

            runner.CallAsync("a", 1, true, 0.5f);
            AssertStartedAndCancelsTheFirst(runs, "AsyncRunner<T1,T2,T3,T4>");
            CollectionAssert.AreEqual(new object[] { "a", 1, true, 0.5f }, runs[0].Arguments);

            runner.CallAsync("b", 2, false, 1.5f);
            AssertSecondCallReplacedTheToken(runs, "AsyncRunner<T1,T2,T3,T4>");
            CollectionAssert.AreEqual(new object[] { "b", 2, false, 1.5f }, runs[1].Arguments);

            Release(runs);
        }

        // Cancel is the one member with no arguments to get wrong, so it is checked once - but on
        // the argumentless runner, which `AsyncRunnerTests` never touches at all.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Cancel_ReachesTheRunInFlight()
        {
            var runs = new List<Run>();

            using var runner = new AsyncRunner(async token =>
            {
                var run = new Run { Token = token };
                runs.Add(run);
                await run.Gate.Task;
            });

            runner.CallAsync();
            Assert.AreEqual(1, runs.Count);
            Assert.IsFalse(runs[0].Token.IsCancellationRequested);

            runner.Cancel();

            Assert.IsTrue(runs[0].Token.IsCancellationRequested);

            Release(runs);
        }
    }
}
