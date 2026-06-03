namespace BH.Shared.States
{
    public abstract class State : IState
    {
        public IStateMachine StateMachine { get; internal set; }
        
        protected State()
        {
            
        }
        protected State(IStateMachine stateMachine)
        {
            StateMachine = stateMachine;
        }

        public virtual void Enter()
        {
            
        }
        public virtual void Exit()
        {
            
        }
    }
}