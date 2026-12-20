#nullable enable

using System;

namespace Macaron.Reactor
{
    /// <include file="../Documentation~/Macaron.Reactor.xml" path="doc/members/member[@name='T:Macaron.Reactor.IStore`2']/*" />
    public interface IStore<out TState, in TIntent>
        where TState : notnull
        where TIntent : notnull
    {
        /// <include file="../Documentation~/Macaron.Reactor.xml" path="doc/members/member[@name='P:Macaron.Reactor.IStore`2.IsFaulted']/*" />
        bool IsFaulted { get; }

        /// <include file="../Documentation~/Macaron.Reactor.xml" path="doc/members/member[@name='P:Macaron.Reactor.IStore`2.CurrentState']/*" />
        TState CurrentState { get; }

        /// <include file="../Documentation~/Macaron.Reactor.xml" path="doc/members/member[@name='E:Macaron.Reactor.IStore`2.StateCommitted']/*" />
        event Action<TState>? StateCommitted;

        /// <include file="../Documentation~/Macaron.Reactor.xml" path="doc/members/member[@name='M:Macaron.Reactor.IStore`2.Dispatch(`1)']/*" />
        void Dispatch(TIntent intent);
    }
}
