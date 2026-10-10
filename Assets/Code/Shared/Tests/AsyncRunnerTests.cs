using System.Collections.Generic;
using System.Threading;
using BH.Shared.Async;
using Cysharp.Threading.Tasks;
using NUnit.Framework;

namespace BH.Shared.Tests
{
    // AsyncRunner is not a re-entrancy guard: CallAsync cancels the run in flight and both bodies still
    // finish, so a second press must be refused in FRONT of it (BusyGateService, BusyGateServiceTests).
    [TestFixture]
    public class AsyncRunnerTests
    {
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void CallAsync_WhileRunning_CancelsTheFirstAndStartsASecond()
        {
            var gates = new List<UniTaskCompletionSource>();
            var tokens = new List<CancellationToken>();
            var finished = 0;

            using var runner = new AsyncRunner<int>(async (_, token) =>
            {
                var gate = new UniTaskCompletionSource();
                gates.Add(gate);
                tokens.Add(token);

                await gate.Task;
                finished++;
            });

            runner.CallAsync(1);
            Assert.AreEqual(1, gates.Count, "The body did not start synchronously.");
            Assert.IsFalse(tokens[0].IsCancellationRequested);

            runner.CallAsync(2);

            Assert.IsTrue(tokens[0].IsCancellationRequested,
                "The first run's token survived a second press - AsyncRunner would then be a guard, and it is not.");
            Assert.AreEqual(2, gates.Count, "The second press did not start a second body.");
            Assert.IsFalse(tokens[1].IsCancellationRequested);

            gates[0].TrySetResult();
            gates[1].TrySetResult();

            // The cancelled body ran to the end all the same: cancellation only reaches awaits that
            // were given the token, and a file already being written was not one of them.
            Assert.AreEqual(2, finished, "A cancelled body is still a body that finishes.");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Cancel_BeforeTheBodyResumes_LeavesItCancelled()
        {
            CancellationToken observed = default;
            var gate = new UniTaskCompletionSource();

            using var runner = new AsyncRunner<int>(async (_, token) =>
            {
                observed = token;
                await gate.Task;
            });

            runner.CallAsync(1);
            Assert.IsFalse(observed.IsCancellationRequested);

            runner.Cancel();
            Assert.IsTrue(observed.IsCancellationRequested);

            gate.TrySetResult();
        }
    }
}
