#nullable enable

using System;
using System.Diagnostics.CodeAnalysis;

namespace Macaron.Reactor
{
    public readonly struct TransitionResult<TState>
        where TState : notnull
    {
        #region Static
        public static readonly TransitionResult<TState> None = default;

        public static TransitionResult<TState> Commit(TState nextState)
        {
            return new TransitionResult<TState>(nextState);
        }

        public static TransitionResult<TState> Commit(TState nextState, Cmd<TState> then)
        {
            return new TransitionResult<TState>(nextState, then);
        }

        public static TransitionResult<TState> Commit(TState nextState, Action<TState> then)
        {
            return Commit(nextState, Cmd.Run(then));
        }

        public static TransitionResult<TState> Commit(TState nextState, Transition<TState> then)
        {
            return Commit(nextState, Cmd.Apply(then));
        }

        public static TransitionResult<TState> Commit(TState nextState, AsyncOperation<TState> then)
        {
            return Commit(nextState, Cmd.Defer(then));
        }

        public static TransitionResult<TState> Then(Cmd<TState> command)
        {
            return new TransitionResult<TState>(command);
        }

        public static TransitionResult<TState> Then(Transition<TState> transition)
        {
            return Then(Cmd.Apply(transition));
        }

        public static TransitionResult<TState> ThenAsync(AsyncOperation<TState> operation)
        {
            return Then(Cmd.Defer(operation));
        }
        #endregion

        #region Fields
        private readonly bool _hasNextState;
        private readonly TState _nextState;
        private readonly Cmd<TState> _nextCommand;
        #endregion

        #region Properties
        internal Cmd<TState> NextCommand => _nextCommand;
        #endregion

        #region Constructors
        public TransitionResult(TState nextState, Cmd<TState> nextCommand = default)
        {
            _hasNextState = true;
            _nextState = nextState;
            _nextCommand = nextCommand;
        }

        private TransitionResult(Cmd<TState> nextCommand)
        {
            _hasNextState = false;
            _nextState = default!;
            _nextCommand = nextCommand;
        }
        #endregion

        #region Methods
        internal bool TryGetNextState([MaybeNullWhen(false)] out TState nextState)
        {
            nextState = _nextState;

            return _hasNextState;
        }
        #endregion
    }
}
