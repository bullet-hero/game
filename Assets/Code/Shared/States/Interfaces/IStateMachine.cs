using System;
using System.Collections.Generic;

namespace BH.Shared.States
{
    public interface IStateMachine
    {
        public IEnumerable<IState> States { get; }
        public IState CurrentState { get; }
        
        public bool CurrentTypeIs<TState>() where TState : IState;
        public bool CurrentTypeIs(Type stateType);
        
        public bool TryEnter<TState>(bool allowCurrent = false) where TState : IState;
        public bool Enter<TState>(bool allowCurrent = false) where TState : IState;
        public void ExitCurrent();
    }
}