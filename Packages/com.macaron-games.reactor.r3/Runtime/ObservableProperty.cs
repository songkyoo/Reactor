#nullable enable

using R3;

namespace Macaron.Reactor
{
    /// <include file="../Documentation~/Macaron.Reactor.R3.xml" path="doc/members/member[@name='T:Macaron.Reactor.ObservableProperty`1']/*" />
    public abstract class ObservableProperty<TValue> : Observable<TValue>
        where TValue : notnull
    {
        /// <include file="../Documentation~/Macaron.Reactor.R3.xml" path="doc/members/member[@name='P:Macaron.Reactor.ObservableProperty`1.CurrentValue']/*" />
        public abstract TValue CurrentValue { get; }
    }
}
