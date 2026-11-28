#nullable enable

using R3;

namespace Macaron.Reactor
{
    public interface IObservableStore<TState, in TIntent, TEffect> : IObservableStore<TState, TIntent>
        where TState : notnull
        where TIntent : notnull
        where TEffect : notnull
    {
        Observable<TEffect> Effects { get; }
    }
}
