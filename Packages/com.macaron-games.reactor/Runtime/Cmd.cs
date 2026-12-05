#nullable enable

using System;

namespace Macaron.Reactor
{
    public readonly struct Cmd
    {
        internal const int StateActionTag = 1;
        internal const int EffectActionTag = 2;
        internal const int StateTransitionTag = 3;
        internal const int EffectTransitionTag = 4;
        internal const int StateAsyncOperationTag = 5;
        internal const int EffectAsyncOperationTag = 6;

        public static Cmd<TState> Run<TState>(Action<TState> action)
            where TState : notnull
        {
            return new Cmd<TState>(StateActionTag, action);
        }

        public static Cmd<TState, TEffect> Run<TState, TEffect>(Action<TState, Action<TEffect>> action)
            where TState : notnull
            where TEffect : notnull
        {
            return new Cmd<TState, TEffect>(EffectActionTag, action);
        }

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
