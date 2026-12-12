#nullable enable

namespace Macaron.Reactor
{
    public delegate void StateAction<in TState, TEffect>(TState state, Effects<TEffect> effects)
        where TState : notnull
        where TEffect : notnull;
}
