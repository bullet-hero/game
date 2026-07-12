using System.Linq;
using System.Text.RegularExpressions;
using BH.Shared.States;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace BH.Shared.Tests
{
    public class StateMachineTests
    {
        private class StateA : State
        {
            public int EnterCount;
            public int ExitCount;

            public override void Enter() => EnterCount++;
            public override void Exit() => ExitCount++;
        }

        private class StateB : State
        {
            public int EnterCount;
            public int ExitCount;

            public override void Enter() => EnterCount++;
            public override void Exit() => ExitCount++;
        }

        // Subclass of StateA, used to probe CurrentTypeIs's exact-type comparison.
        private class DerivedStateA : StateA
        {
        }

        private class TestMachine : StateMachine
        {
        }

        private static readonly Regex AnyMessage = new(".*");

        // ==================== Add / Create / Get / Remove ====================

        [Test]
        public void AddGeneric_NewState_ReturnsTrueAndRegistersIt()
        {
            var machine = new TestMachine();
            Assert.IsTrue(machine.Add<StateA>());
            Assert.IsNotNull(machine.Get<StateA>());
        }

        [Test]
        public void AddGeneric_AlreadyAdded_ReturnsFalse()
        {
            var machine = new TestMachine();
            machine.Add<StateA>();

            LogAssert.Expect(LogType.Error, AnyMessage);
            Assert.IsFalse(machine.Add<StateA>());
        }

        [Test]
        public void Create_SetsStateMachineReferenceOnNewInstance()
        {
            var machine = new TestMachine();
            var state = machine.Create<StateA>();

            Assert.AreSame(machine, state.StateMachine);
        }

        [Test]
        public void Add_IState_DuplicateType_ReturnsFalse()
        {
            var machine = new TestMachine();
            Assert.IsTrue(machine.Add(new StateA()));

            LogAssert.Expect(LogType.Error, AnyMessage);
            Assert.IsFalse(machine.Add(new StateA()));
        }

        [Test]
        public void Get_Registered_ReturnsSameInstanceAddedEarlier()
        {
            var machine = new TestMachine();
            var added = new StateA();
            machine.Add(added);

            Assert.AreSame(added, machine.Get<StateA>());
        }

        [Test]
        public void Get_NotRegistered_ReturnsNull()
        {
            var machine = new TestMachine();

            LogAssert.Expect(LogType.Error, AnyMessage);
            Assert.IsNull(machine.Get<StateA>());
        }

        [Test]
        public void Remove_Registered_ReturnsTrueAndUnregistersIt()
        {
            var machine = new TestMachine();
            var state = new StateA();
            machine.Add(state);

            Assert.IsTrue(machine.Remove(state));
            Assert.IsFalse(machine.States.Contains(state));
        }

        [Test]
        public void Remove_NotRegistered_ReturnsFalse()
        {
            var machine = new TestMachine();

            LogAssert.Expect(LogType.Error, AnyMessage);
            Assert.IsFalse(machine.Remove(new StateA()));
        }

        [Test]
        public void States_ReturnsEveryRegisteredState()
        {
            var machine = new TestMachine();
            var a = new StateA();
            var b = new StateB();
            machine.Add(a);
            machine.Add(b);

            CollectionAssert.AreEquivalent(new IState[] { a, b }, machine.States);
        }

        // ==================== Enter / TryEnter / ExitCurrent ====================

        [Test]
        public void EnterGeneric_RegisteredState_SetsCurrentStateAndCallsEnter()
        {
            var machine = new TestMachine();
            machine.Add<StateA>();

            Assert.IsTrue(machine.Enter<StateA>());
            Assert.IsInstanceOf<StateA>(machine.CurrentState);
            Assert.AreEqual(1, ((StateA)machine.CurrentState).EnterCount);
        }

        [Test]
        public void EnterGeneric_SwitchingState_CallsExitOnPrevious()
        {
            var machine = new TestMachine();
            machine.Add<StateA>();
            machine.Add<StateB>();

            machine.Enter<StateA>();
            var stateA = (StateA)machine.CurrentState;
            machine.Enter<StateB>();

            Assert.AreEqual(1, stateA.ExitCount);
            Assert.IsInstanceOf<StateB>(machine.CurrentState);
        }

        [Test]
        public void EnterGeneric_SameStateWithoutAllowCurrent_ReturnsFalseAndDoesNotReenter()
        {
            var machine = new TestMachine();
            machine.Add<StateA>();
            machine.Enter<StateA>();
            var stateA = (StateA)machine.CurrentState;

            Assert.IsFalse(machine.Enter<StateA>());
            Assert.AreEqual(1, stateA.EnterCount);
        }

        [Test]
        public void EnterGeneric_SameStateWithAllowCurrent_ReentersAndCallsEnterAgain()
        {
            var machine = new TestMachine();
            machine.Add<StateA>();
            machine.Enter<StateA>();
            var stateA = (StateA)machine.CurrentState;

            Assert.IsTrue(machine.Enter<StateA>(allowCurrent: true));

            Assert.AreEqual(2, stateA.EnterCount);
            Assert.AreEqual(1, stateA.ExitCount);
        }

        [Test]
        public void EnterGeneric_UnregisteredState_ReturnsFalse()
        {
            var machine = new TestMachine();

            LogAssert.Expect(LogType.Error, AnyMessage);
            Assert.IsFalse(machine.Enter<StateA>());
        }

        [Test]
        public void TryEnterGeneric_RegisteredState_ReturnsTrueAndEnters()
        {
            var machine = new TestMachine();
            machine.Add<StateA>();

            Assert.IsTrue(machine.TryEnter<StateA>());
            Assert.IsInstanceOf<StateA>(machine.CurrentState);
        }

        [Test]
        public void TryEnterGeneric_UnregisteredState_ReturnsFalseWithoutLogging()
        {
            var machine = new TestMachine();
            Assert.IsFalse(machine.TryEnter<StateA>());
        }

        [Test]
        public void TryEnterGeneric_SameStateWithoutAllowCurrent_ReturnsFalse()
        {
            var machine = new TestMachine();
            machine.Add<StateA>();
            machine.TryEnter<StateA>();

            Assert.IsFalse(machine.TryEnter<StateA>());
        }

        [Test]
        public void ExitCurrent_ActiveState_CallsExitAndClearsCurrentState()
        {
            var machine = new TestMachine();
            machine.Add<StateA>();
            machine.Enter<StateA>();
            var stateA = (StateA)machine.CurrentState;

            machine.ExitCurrent();

            Assert.AreEqual(1, stateA.ExitCount);
            Assert.IsNull(machine.CurrentState);
        }

        [Test]
        public void ExitCurrent_NoActiveState_DoesNotThrow()
        {
            var machine = new TestMachine();
            Assert.DoesNotThrow(() => machine.ExitCurrent());
        }

        // ==================== CurrentTypeIs ====================

        [Test]
        public void CurrentTypeIs_Generic_ExactCurrentType_ReturnsTrue()
        {
            var machine = new TestMachine();
            machine.Add<StateA>();
            machine.Enter<StateA>();

            Assert.IsTrue(machine.CurrentTypeIs<StateA>());
            Assert.IsFalse(machine.CurrentTypeIs<StateB>());
        }

        [Test]
        public void CurrentTypeIs_Generic_NoCurrentState_ReturnsFalse()
        {
            var machine = new TestMachine();
            Assert.IsFalse(machine.CurrentTypeIs<StateA>());
        }

        [Test]
        public void CurrentTypeIs_ByType_MatchesCurrentType()
        {
            var machine = new TestMachine();
            machine.Add<StateA>();
            machine.Enter<StateA>();

            Assert.IsTrue(machine.CurrentTypeIs(typeof(StateA)));
            Assert.IsFalse(machine.CurrentTypeIs(typeof(StateB)));
        }

        [Test]
        public void CurrentTypeIs_ByType_NullType_ReturnsFalse()
        {
            var machine = new TestMachine();
            machine.Add<StateA>();
            machine.Enter<StateA>();

            Assert.IsFalse(machine.CurrentTypeIs(null));
        }

        [Test]
        public void CurrentTypeIs_Generic_UsesExactTypeNotIsARelationship()
        {
            // Edge case: CurrentTypeIs compares GetType() == typeof(TState) exactly, while
            // Enter<TState>'s reentry guard uses "CurrentState is TState" (an is-a check).
            // A DerivedStateA instance IS a StateA, but CurrentTypeIs<StateA>() still says no -
            // don't assume the two checks agree if state classes ever get subclassed further.
            var machine = new TestMachine();
            machine.Add(new DerivedStateA());
            machine.Enter<DerivedStateA>();

            Assert.IsTrue(machine.CurrentState is StateA);
            Assert.IsFalse(machine.CurrentTypeIs<StateA>());
            Assert.IsTrue(machine.CurrentTypeIs<DerivedStateA>());
        }
    }
}
