#nullable enable

using System;

namespace Macaron.Reactor
{
    /// <include file="../Documentation~/Macaron.Reactor.xml" path="doc/members/member[@name='T:Macaron.Reactor.IStore`3']/*" />
    public interface IStore<out TState, in TIntent, out TEffect> : IStore<TState, TIntent>
        where TState : notnull
        where TIntent : notnull
        where TEffect : notnull
    {
        /// <include file="../Documentation~/Macaron.Reactor.xml" path="doc/members/member[@name='E:Macaron.Reactor.IStore`3.EffectEmitted']/*" />
        event Action<TEffect>? EffectEmitted;
    }
}
