#nullable enable

namespace Macaron.Reactor
{
    public delegate TransitionResult<TState> Transition<TState>(TState state)
        where TState : notnull;
}
