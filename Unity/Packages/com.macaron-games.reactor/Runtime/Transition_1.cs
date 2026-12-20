#nullable enable

namespace Macaron.Reactor
{
    /// <include file="../Documentation~/Macaron.Reactor.xml" path="doc/members/member[@name='T:Macaron.Reactor.Transition`1']/*" />
    public delegate TransitionResult<TState> Transition<TState>(TState state)
        where TState : notnull;
}
