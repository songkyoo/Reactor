#nullable enable

using System.Diagnostics.CodeAnalysis;

namespace Macaron.Reactor
{
    /// <include file="../Documentation~/Macaron.Reactor.xml" path="doc/members/member[@name='T:Macaron.Reactor.TransitionResult`1']/*" />
    public readonly struct TransitionResult<TState>
        where TState : notnull
    {
        #region Static
        /// <include file="../Documentation~/Macaron.Reactor.xml" path="doc/members/member[@name='F:Macaron.Reactor.TransitionResult`1.None']/*" />
        public static readonly TransitionResult<TState> None = default;

        /// <include file="../Documentation~/Macaron.Reactor.xml" path="doc/members/member[@name='M:Macaron.Reactor.TransitionResult`1.Commit(`0)']/*" />
        public static TransitionResult<TState> Commit(TState nextState)
        {
            return new TransitionResult<TState>(nextState);
        }

        /// <include file="../Documentation~/Macaron.Reactor.xml" path="doc/members/member[@name='M:Macaron.Reactor.TransitionResult`1.Commit(`0,Macaron.Reactor.Cmd{`0})']/*" />
        public static TransitionResult<TState> Commit(TState nextState, Cmd<TState> then)
        {
            return new TransitionResult<TState>(nextState, then);
        }

        /// <include file="../Documentation~/Macaron.Reactor.xml" path="doc/members/member[@name='M:Macaron.Reactor.TransitionResult`1.Commit(`0,Macaron.Reactor.Transition{`0})']/*" />
        public static TransitionResult<TState> Commit(TState nextState, Transition<TState> then)
        {
            return Commit(nextState, Cmd.Apply(then));
        }

        /// <include file="../Documentation~/Macaron.Reactor.xml" path="doc/members/member[@name='M:Macaron.Reactor.TransitionResult`1.Commit(`0,Macaron.Reactor.AsyncOperation{`0})']/*" />
        public static TransitionResult<TState> Commit(TState nextState, AsyncOperation<TState> then)
        {
            return Commit(nextState, Cmd.Defer(then));
        }

        /// <include file="../Documentation~/Macaron.Reactor.xml" path="doc/members/member[@name='M:Macaron.Reactor.TransitionResult`1.Then(Macaron.Reactor.Cmd{`0})']/*" />
        public static TransitionResult<TState> Then(Cmd<TState> command)
        {
            return new TransitionResult<TState>(command);
        }

        /// <include file="../Documentation~/Macaron.Reactor.xml" path="doc/members/member[@name='M:Macaron.Reactor.TransitionResult`1.Then(Macaron.Reactor.Transition{`0})']/*" />
        public static TransitionResult<TState> Then(Transition<TState> transition)
        {
            return Then(Cmd.Apply(transition));
        }

        /// <include file="../Documentation~/Macaron.Reactor.xml" path="doc/members/member[@name='M:Macaron.Reactor.TransitionResult`1.Then(Macaron.Reactor.AsyncOperation{`0})']/*" />
        public static TransitionResult<TState> Then(AsyncOperation<TState> operation)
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
        /// <include file="../Documentation~/Macaron.Reactor.xml" path="doc/members/member[@name='M:Macaron.Reactor.TransitionResult`1.#ctor(`0,Macaron.Reactor.Cmd{`0})']/*" />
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
