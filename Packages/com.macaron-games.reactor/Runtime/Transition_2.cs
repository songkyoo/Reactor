#nullable enable

namespace Macaron.Reactor
{
    public delegate TransitionResult<TState, TEffect> Transition<TState, TEffect>(
        TState state,
        Effects<TEffect> effects
    )
        where TState : notnull
        where TEffect : notnull;
}
