#nullable enable

namespace Macaron.Reactor
{
    public readonly struct Cmd
    {
        public static Cmd<TState> Apply<TState>(Transition<TState> transition)
            where TState : notnull
        {
            return new Cmd<TState>(tag: 1, transition);
        }

        public static Cmd<TState> Defer<TState>(AsyncOperation<TState> asyncOperation)
            where TState : notnull
        {
            return new Cmd<TState>(tag: 2, asyncOperation);
        }

        public static Cmd<TState, TEffect> Apply<TState, TEffect>(Transition<TState, TEffect> transition)
            where TState : notnull
            where TEffect : notnull
        {
            return new Cmd<TState, TEffect>(tag: 3, transition);
        }

        public static Cmd<TState, TEffect> Defer<TState, TEffect>(AsyncOperation<TState, TEffect> asyncOperation)
            where TState : notnull
            where TEffect : notnull
        {
            return new Cmd<TState, TEffect>(tag: 4, asyncOperation);
        }
    }
}
