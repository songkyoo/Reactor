#nullable enable

using R3;

namespace Macaron.Reactor
{
    /// <include file="../Documentation~/Macaron.Reactor.R3.xml" path="doc/members/member[@name='T:Macaron.Reactor.IObservableStore`3']/*" />
    public interface IObservableStore<TState, in TIntent, TEffect> : IObservableStore<TState, TIntent>
        where TState : notnull
        where TIntent : notnull
        where TEffect : notnull
    {
        /// <include file="../Documentation~/Macaron.Reactor.R3.xml" path="doc/members/member[@name='P:Macaron.Reactor.IObservableStore`3.Effects']/*" />
        Observable<TEffect> Effects { get; }
    }
}
