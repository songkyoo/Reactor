#nullable enable

namespace Macaron.Reactor
{
    public readonly struct Cmd
    {
        public static Cmd<TState> Sync<TState>(Transition<TState> transition)
            where TState : notnull
        {
            return new Cmd<TState>(tag: 1, transition);
        }

        public static Cmd<TState> Async<TState>(AsyncOperation<TState> asyncOperation)
            where TState : notnull
        {
            return new Cmd<TState>(tag: 2, asyncOperation);
        }

        public static Cmd<TState, TEffect> Sync<TState, TEffect>(Transition<TState, TEffect> transition)
            where TState : notnull
            where TEffect : notnull
        {
            return new Cmd<TState, TEffect>(tag: 3, transition);
        }

        public static Cmd<TState, TEffect> Async<TState, TEffect>(AsyncOperation<TState, TEffect> asyncOperation)
            where TState : notnull
            where TEffect : notnull
        {
            return new Cmd<TState, TEffect>(tag: 4, asyncOperation);
        }
    }
}
