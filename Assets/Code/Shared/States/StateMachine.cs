using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace BH.Shared.States
{
    public abstract class StateMachine : IStateMachine
    {
        private readonly Dictionary<Type, IState> _states = new();

        protected bool LogActions = false;
        
        public IEnumerable<IState> States => _states.Values;
        public IState CurrentState { get; private set; }
        
        public bool Add<TState>() where TState : State, new()
        {
            var state = Create<TState>();
            return Add(state);
        }
        
        public TState Create<TState>() where TState : State, new()
        {
            var state = new TState();
            state.StateMachine = this;
            return state;
        }
        
        public TState Get<TState>() where TState : State, new()
        {
            if (!_states.TryGetValue(typeof(TState), out var state))
            {
                Debug.LogError($"{GetHeader()}: Can't get {typeof(TState).Name} from {GetType().Name}");
                return null;
            }
            return (TState)state;
        }

        public bool Add(IState state)
        {
            if (!_states.TryAdd(state.GetType(), state))
            {
                Debug.LogError($"{GetHeader()}: Can't add already added {state.GetType().Name} into {GetType().Name}");
                return false;
            }
            return true;
        }
        public bool Remove(IState state)
        {
            if (!_states.Remove(state.GetType()))
            {
                Debug.LogError($"{GetHeader()}: Can't remove already removed {state.GetType().Name} from {GetType().Name}");
                return false;
            }
            return true;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool CurrentTypeIs<TState>() where TState : IState
        {
            return CurrentState != null && CurrentState.GetType() == typeof(TState);
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool CurrentTypeIs(Type stateType)
        {
            return CurrentState != null && stateType != null && CurrentState.GetType() == stateType;
        }

        public bool TryEnter<TState>(bool allowCurrent = false) where TState : IState
        {
            if (!allowCurrent && CurrentState is TState)
                return false;
            
            if (!_states.TryGetValue(typeof(TState), out var nextState))
                return false;

            EnterInternal(nextState);
            return true;
        }
        public bool Enter<TState>(bool allowCurrent = false) where TState : IState
        {
            if (!allowCurrent && CurrentState is TState)
            {
                Debug.LogWarning($"{GetHeader()}: You try to reenter into current {CurrentState.GetType().Name}, " +
                                 "if this intended behavior, set allowCurrent = true");
                return false;
            }
            
            var type = typeof(TState);
            if (!_states.TryGetValue(type, out var nextState))
            {
                Debug.LogError($"{GetHeader()}: Can't enter unregistered state {type.Name} in {GetType().Name}");
                return false;
            }

            EnterInternal(nextState);
            return true;
        }
        public virtual void ExitCurrent()
        {
            if (CurrentState == null) return;
            
            if (LogActions)
                Debug.Log($"{GetHeader()}: Exit {CurrentState.GetType().Name}");
            
            CurrentState.Exit();
            CurrentState = null;
        }

        protected virtual void EnterInternal(IState nextState)
        {
            IState prevState = null;
            if (CurrentState != null)
            {
                prevState = CurrentState;
                ExitCurrent();
            }
            
            CurrentState = nextState;

            if (LogActions)
            {
                Debug.Log(prevState == null
                    ? $"{GetHeader()}: Enter {CurrentState.GetType().Name}" 
                    : $"{GetHeader()}: Enter {CurrentState.GetType().Name} (prev {prevState.GetType().Name})");
            }
            
            CurrentState.Enter();
        }

        private string GetHeader()
        {
#if UNITY_EDITOR
            return $"[<b><color=#FFD700>{GetType().Name}</color></b>]";
#else
            return $"[{GetType().Name}]";
#endif
        }
    }
}