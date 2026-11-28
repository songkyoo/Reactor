#nullable enable

using System;

namespace Macaron.Reactor
{
    public interface IStore<out TState, in TIntent>
        where TState : notnull
        where TIntent : notnull
    {
        TState CurrentState { get; }

        event Action<TState>? StateCommitted;

        void Dispatch(TIntent intent);
    }
}
