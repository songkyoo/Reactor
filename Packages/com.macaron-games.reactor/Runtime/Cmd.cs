#nullable enable

namespace Macaron.Reactor
{
    /// <include file="../Documentation~/Macaron.Reactor.xml" path="doc/members/member[@name='T:Macaron.Reactor.Cmd']/*" />
    public readonly struct Cmd
    {
        internal const int StateTransitionTag = 1;
        internal const int EffectTransitionTag = 2;
        internal const int StateAsyncOperationTag = 3;
        internal const int EffectAsyncOperationTag = 4;

        /// <include file="../Documentation~/Macaron.Reactor.xml" path="doc/members/member[@name='M:Macaron.Reactor.Cmd.Apply``1(Macaron.Reactor.Transition{``0})']/*" />
        public static Cmd<TState> Apply<TState>(Transition<TState> transition)
            where TState : notnull
        {
            return new Cmd<TState>(StateTransitionTag, transition);
        }

        /// <include file="../Documentation~/Macaron.Reactor.xml" path="doc/members/member[@name='M:Macaron.Reactor.Cmd.Apply``2(Macaron.Reactor.Transition{``0,``1})']/*" />
        public static Cmd<TState, TEffect> Apply<TState, TEffect>(Transition<TState, TEffect> transition)
            where TState : notnull
            where TEffect : notnull
        {
            return new Cmd<TState, TEffect>(EffectTransitionTag, transition);
        }

        /// <include file="../Documentation~/Macaron.Reactor.xml" path="doc/members/member[@name='M:Macaron.Reactor.Cmd.Defer``1(Macaron.Reactor.AsyncOperation{``0})']/*" />
        public static Cmd<TState> Defer<TState>(AsyncOperation<TState> asyncOperation)
            where TState : notnull
        {
            return new Cmd<TState>(StateAsyncOperationTag, asyncOperation);
        }

        /// <include file="../Documentation~/Macaron.Reactor.xml" path="doc/members/member[@name='M:Macaron.Reactor.Cmd.Defer``2(Macaron.Reactor.AsyncOperation{``0,``1})']/*" />
        public static Cmd<TState, TEffect> Defer<TState, TEffect>(AsyncOperation<TState, TEffect> asyncOperation)
            where TState : notnull
            where TEffect : notnull
        {
            return new Cmd<TState, TEffect>(EffectAsyncOperationTag, asyncOperation);
        }
    }
}
