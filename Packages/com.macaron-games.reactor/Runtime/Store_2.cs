#nullable enable

using System;

namespace Macaron.Reactor
{
    public sealed class Store<TState, TIntent> : IStore<TState, TIntent>, IDisposable
        where TState : notnull
        where TIntent : notnull
    {
        #region Types
        private readonly struct NoEffect
        {
        }
        #endregion

        #region Fields
        private readonly Store<TState, TIntent, NoEffect> _store;
        #endregion

        #region Constructors
        public Store(
            Func<TState, TIntent, TransitionResult<TState>> update,
            TState initialState,
            Action<Action>? scheduleAsyncCompletion = null,
            Action<Exception>? reportUnhandledException = null
        )
        {
            _store = new Store<TState, TIntent, NoEffect>(
                update: (state, intent) => update(state, intent),
                initialState,
                scheduleAsyncCompletion,
                reportUnhandledException
            );
        }
        #endregion

        #region IStore<TState, TIntent> Interface
        public TState CurrentState => _store.CurrentState;

        public event Action<TState>? StateCommitted
        {
            add => _store.StateCommitted += value;
            remove => _store.StateCommitted -= value;
        }

        public void Dispatch(TIntent intent)
        {
            _store.Dispatch(intent);
        }
        #endregion

        #region IDisposable Interface
        public void Dispose()
        {
            _store.Dispose();
        }
        #endregion
    }
}
