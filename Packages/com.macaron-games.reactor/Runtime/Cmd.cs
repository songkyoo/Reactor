#nullable enable

namespace Macaron.Reactor
{
    public readonly struct Cmd
    {
        internal const int StateTransitionTag = 1;
        internal const int EffectTransitionTag = 2;
        internal const int StateAsyncOperationTag = 3;
        internal const int EffectAsyncOperationTag = 4;

        public static Cmd<TState> Apply<TState>(Transition<TState> transition)
            where TState : notnull
        {
            return new Cmd<TState>(StateTransitionTag, transition);
        }

        public static Cmd<TState, TEffect> Apply<TState, TEffect>(Transition<TState, TEffect> transition)
            where TState : notnull
            where TEffect : notnull
        {
            return new Cmd<TState, TEffect>(EffectTransitionTag, transition);
        }

        public static Cmd<TState> Defer<TState>(AsyncOperation<TState> asyncOperation)
            where TState : notnull
        {
            return new Cmd<TState>(StateAsyncOperationTag, asyncOperation);
        }

        public static Cmd<TState, TEffect> Defer<TState, TEffect>(AsyncOperation<TState, TEffect> asyncOperation)
            where TState : notnull
            where TEffect : notnull
        {
            return new Cmd<TState, TEffect>(EffectAsyncOperationTag, asyncOperation);
        }
    }
}
