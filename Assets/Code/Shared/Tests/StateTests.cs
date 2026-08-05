using BH.Shared.States;
using NUnit.Framework;

namespace BH.Shared.Tests
{
    public class StateTests
    {
        private class PlainState : State
        {
        }

        private class TrackingState : State
        {
            public int EnterCount;
            public int ExitCount;

            public override void Enter() => EnterCount++;
            public override void Exit() => ExitCount++;
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Constructor_Parameterless_StateMachineIsNull()
        {
            var state = new PlainState();
            Assert.IsNull(state.StateMachine);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Constructor_WithStateMachine_ExposesIt()
        {
            var machine = new TestStateMachine();
            var state = new ConstructedState(machine);

            Assert.AreSame(machine, state.StateMachine);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Enter_DefaultImplementation_DoesNotThrow()
        {
            Assert.DoesNotThrow(() => new PlainState().Enter());
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Exit_DefaultImplementation_DoesNotThrow()
        {
            Assert.DoesNotThrow(() => new PlainState().Exit());
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Enter_OverriddenImplementation_IsInvoked()
        {
            var state = new TrackingState();
            state.Enter();
            Assert.AreEqual(1, state.EnterCount);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Exit_OverriddenImplementation_IsInvoked()
        {
            var state = new TrackingState();
            state.Exit();
            Assert.AreEqual(1, state.ExitCount);
        }

        private class ConstructedState : State
        {
            public ConstructedState(IStateMachine stateMachine) : base(stateMachine)
            {
            }
        }

        private class TestStateMachine : StateMachine
        {
        }
    }
}
