#nullable enable

using System;
using System.Diagnostics.CodeAnalysis;

namespace Macaron.Reactor
{
    public readonly struct TransitionResult<TState, TEffect>
        where TState : notnull
        where TEffect : notnull
    {
        #region Static
        public static readonly TransitionResult<TState, TEffect> None = default;

        public static TransitionResult<TState, TEffect> Commit(TState nextState)
        {
            return new TransitionResult<TState, TEffect>(nextState);
        }

        public static TransitionResult<TState, TEffect> Commit(TState nextState, Cmd<TState, TEffect> then)
        {
            return new TransitionResult<TState, TEffect>(nextState, then);
        }

        public static TransitionResult<TState, TEffect> Commit(TState nextState, Action<TState, Action<TEffect>> then)
        {
            return Commit(nextState, Cmd.Run(then));
        }

        public static TransitionResult<TState, TEffect> Commit(TState nextState, Transition<TState> then)
        {
            return Commit(nextState, Cmd.Apply(then));
        }

        public static TransitionResult<TState, TEffect> Commit(TState nextState, Transition<TState, TEffect> then)
        {
            return Commit(nextState, Cmd.Apply(then));
        }

        public static TransitionResult<TState, TEffect> Commit(TState nextState, AsyncOperation<TState> then)
        {
            return Commit(nextState, Cmd.Defer(then));
        }

        public static TransitionResult<TState, TEffect> Commit(TState nextState, AsyncOperation<TState, TEffect> then)
        {
            return Commit(nextState, Cmd.Defer(then));
        }

        public static TransitionResult<TState, TEffect> Then(Cmd<TState, TEffect> command)
        {
            return new TransitionResult<TState, TEffect>(command);
        }

        public static TransitionResult<TState, TEffect> Then(Transition<TState> transition)
        {
            return Then(Cmd.Apply(transition));
        }

        public static TransitionResult<TState, TEffect> Then(Transition<TState, TEffect> transition)
        {
            return Then(Cmd.Apply(transition));
        }

        public static TransitionResult<TState, TEffect> ThenAsync(AsyncOperation<TState> operation)
        {
            return Then(Cmd.Defer(operation));
        }

        public static TransitionResult<TState, TEffect> ThenAsync(AsyncOperation<TState, TEffect> operation)
        {
            return Then(Cmd.Defer(operation));
        }
        #endregion

        #region Conversion Operators
        public static implicit operator TransitionResult<TState, TEffect>(TransitionResult<TState> result)
        {
            if (result.TryGetNextState(out var nextState))
            {
                return Commit(nextState, then: result.NextCommand);
            }

            return Then(result.NextCommand);
        }
        #endregion

        #region Fields
        private readonly bool _hasNextState;
        private readonly TState _nextState;
        private readonly Cmd<TState, TEffect> _nextCommand;
        #endregion

        #region Properties
        internal Cmd<TState, TEffect> NextCommand => _nextCommand;
        #endregion

        #region Constructors
        public TransitionResult(TState nextState, Cmd<TState, TEffect> nextCommand = default)
        {
            _hasNextState = true;
            _nextState = nextState;
            _nextCommand = nextCommand;
        }

        private TransitionResult(Cmd<TState, TEffect> nextCommand)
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
