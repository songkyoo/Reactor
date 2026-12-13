#nullable enable

namespace Macaron.Reactor
{
    /// <include file="../Documentation~/Macaron.Reactor.xml" path="doc/members/member[@name='T:Macaron.Reactor.Transition`2']/*" />
    public delegate TransitionResult<TState, TEffect> Transition<TState, TEffect>(
        TState state,
        Effects<TEffect> effects
    )
        where TState : notnull
        where TEffect : notnull;
}
