#nullable enable

namespace Macaron.Reactor
{
    /// <include file="../Documentation~/Macaron.Reactor.xml" path="doc/members/member[@name='T:Macaron.Reactor.Update`3']/*" />
    public delegate TransitionResult<TState, TEffect> Update<TState, in TIntent, TEffect>(
        TState state,
        TIntent intent,
        Effects<TEffect> effects
    )
        where TState : notnull
        where TIntent : notnull
        where TEffect : notnull;
}
