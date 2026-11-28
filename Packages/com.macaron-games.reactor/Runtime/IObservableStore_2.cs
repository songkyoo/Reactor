#nullable enable

namespace Macaron.Reactor
{
    public interface IObservableStore<TState, in TIntent>
        where TState : notnull
        where TIntent : notnull
    {
        ObservableProperty<TState> State { get; }

        void Dispatch(TIntent intent);
    }
}
