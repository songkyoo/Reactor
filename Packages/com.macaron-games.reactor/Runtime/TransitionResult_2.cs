#nullable enable

using System.Diagnostics.CodeAnalysis;

namespace Macaron.Reactor
{
    /// <include file="../Documentation~/Macaron.Reactor.xml" path="doc/members/member[@name='T:Macaron.Reactor.TransitionResult`2']/*" />
    public readonly struct TransitionResult<TState, TEffect>
        where TState : notnull
        where TEffect : notnull
    {
        #region Static
        /// <include file="../Documentation~/Macaron.Reactor.xml" path="doc/members/member[@name='F:Macaron.Reactor.TransitionResult`2.None']/*" />
        public static readonly TransitionResult<TState, TEffect> None = default;

        /// <include file="../Documentation~/Macaron.Reactor.xml" path="doc/members/member[@name='M:Macaron.Reactor.TransitionResult`2.Commit(`0)']/*" />
        public static TransitionResult<TState, TEffect> Commit(TState nextState)
        {
            return new TransitionResult<TState, TEffect>(nextState);
        }

        /// <include file="../Documentation~/Macaron.Reactor.xml" path="doc/members/member[@name='M:Macaron.Reactor.TransitionResult`2.Commit(`0,Macaron.Reactor.Cmd{`0,`1})']/*" />
        public static TransitionResult<TState, TEffect> Commit(TState nextState, Cmd<TState, TEffect> then)
        {
            return new TransitionResult<TState, TEffect>(nextState, then);
        }

        /// <include file="../Documentation~/Macaron.Reactor.xml" path="doc/members/member[@name='M:Macaron.Reactor.TransitionResult`2.Commit(`0,Macaron.Reactor.Transition{`0})']/*" />
        public static TransitionResult<TState, TEffect> Commit(TState nextState, Transition<TState> then)
        {
            return Commit(nextState, Cmd.Apply(then));
        }

        /// <include file="../Documentation~/Macaron.Reactor.xml" path="doc/members/member[@name='M:Macaron.Reactor.TransitionResult`2.Commit(`0,Macaron.Reactor.Transition{`0,`1})']/*" />
        public static TransitionResult<TState, TEffect> Commit(TState nextState, Transition<TState, TEffect> then)
        {
            return Commit(nextState, Cmd.Apply(then));
        }

        /// <include file="../Documentation~/Macaron.Reactor.xml" path="doc/members/member[@name='M:Macaron.Reactor.TransitionResult`2.Commit(`0,Macaron.Reactor.AsyncOperation{`0})']/*" />
        public static TransitionResult<TState, TEffect> Commit(TState nextState, AsyncOperation<TState> then)
        {
            return Commit(nextState, Cmd.Defer(then));
        }

        /// <include file="../Documentation~/Macaron.Reactor.xml" path="doc/members/member[@name='M:Macaron.Reactor.TransitionResult`2.Commit(`0,Macaron.Reactor.AsyncOperation{`0,`1})']/*" />
        public static TransitionResult<TState, TEffect> Commit(TState nextState, AsyncOperation<TState, TEffect> then)
        {
            return Commit(nextState, Cmd.Defer(then));
        }

        /// <include file="../Documentation~/Macaron.Reactor.xml" path="doc/members/member[@name='M:Macaron.Reactor.TransitionResult`2.Then(Macaron.Reactor.Cmd{`0,`1})']/*" />
        public static TransitionResult<TState, TEffect> Then(Cmd<TState, TEffect> command)
        {
            return new TransitionResult<TState, TEffect>(command);
        }

        /// <include file="../Documentation~/Macaron.Reactor.xml" path="doc/members/member[@name='M:Macaron.Reactor.TransitionResult`2.Then(Macaron.Reactor.Transition{`0})']/*" />
        public static TransitionResult<TState, TEffect> Then(Transition<TState> transition)
        {
            return Then(Cmd.Apply(transition));
        }

        /// <include file="../Documentation~/Macaron.Reactor.xml" path="doc/members/member[@name='M:Macaron.Reactor.TransitionResult`2.Then(Macaron.Reactor.Transition{`0,`1})']/*" />
        public static TransitionResult<TState, TEffect> Then(Transition<TState, TEffect> transition)
        {
            return Then(Cmd.Apply(transition));
        }

        /// <include file="../Documentation~/Macaron.Reactor.xml" path="doc/members/member[@name='M:Macaron.Reactor.TransitionResult`2.Then(Macaron.Reactor.AsyncOperation{`0})']/*" />
        public static TransitionResult<TState, TEffect> Then(AsyncOperation<TState> operation)
        {
            return Then(Cmd.Defer(operation));
        }

        /// <include file="../Documentation~/Macaron.Reactor.xml" path="doc/members/member[@name='M:Macaron.Reactor.TransitionResult`2.Then(Macaron.Reactor.AsyncOperation{`0,`1})']/*" />
        public static TransitionResult<TState, TEffect> Then(AsyncOperation<TState, TEffect> operation)
        {
            return Then(Cmd.Defer(operation));
        }
        #endregion

        #region Conversion Operators
        /// <include file="../Documentation~/Macaron.Reactor.xml" path="doc/members/member[@name='M:Macaron.Reactor.TransitionResult`2.op_Implicit(Macaron.Reactor.TransitionResult{`0})~Macaron.Reactor.TransitionResult{`0,`1}']/*" />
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
        /// <include file="../Documentation~/Macaron.Reactor.xml" path="doc/members/member[@name='M:Macaron.Reactor.TransitionResult`2.#ctor(`0,Macaron.Reactor.Cmd{`0,`1})']/*" />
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
