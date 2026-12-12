#nullable enable

namespace Macaron.Reactor
{
    public delegate TransitionResult<TState, TEffect> Update<TState, in TIntent, TEffect>(
        TState state,
        TIntent intent,
        Effects<TEffect> effects
    )
        where TState : notnull
        where TIntent : notnull
        where TEffect : notnull;
}
