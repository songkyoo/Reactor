#nullable enable

using R3;

namespace Macaron.Reactor
{
    public abstract class ObservableProperty<TValue> : Observable<TValue>
        where TValue : notnull
    {
        public abstract TValue CurrentValue { get; }
    }
}
