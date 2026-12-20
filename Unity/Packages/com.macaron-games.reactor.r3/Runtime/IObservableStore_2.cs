#nullable enable

namespace Macaron.Reactor
{
    /// <include file="../Documentation~/Macaron.Reactor.R3.xml" path="doc/members/member[@name='T:Macaron.Reactor.IObservableStore`2']/*" />
    public interface IObservableStore<TState, in TIntent>
        where TState : notnull
        where TIntent : notnull
    {
        /// <include file="../Documentation~/Macaron.Reactor.R3.xml" path="doc/members/member[@name='P:Macaron.Reactor.IObservableStore`2.IsFaulted']/*" />
        bool IsFaulted { get; }

        /// <include file="../Documentation~/Macaron.Reactor.R3.xml" path="doc/members/member[@name='P:Macaron.Reactor.IObservableStore`2.State']/*" />
        ObservableProperty<TState> State { get; }

        /// <include file="../Documentation~/Macaron.Reactor.R3.xml" path="doc/members/member[@name='M:Macaron.Reactor.IObservableStore`2.Dispatch(`1)']/*" />
        void Dispatch(TIntent intent);
    }
}
