#nullable enable

using System;

namespace Macaron.Reactor
{
    public sealed class ObservableStore<TState, TIntent> : IObservableStore<TState, TIntent>, IDisposable
        where TState : notnull
        where TIntent : notnull
    {
        #region Types
        private readonly struct NoEffect
        {
        }
        #endregion

        #region Fields
        private readonly ObservableStore<TState, TIntent, NoEffect> _store;
        #endregion

        #region Constructors
        public ObservableStore(
            Func<TState, TIntent, TransitionResult<TState>> update,
            TState initialState,
            Action<Action>? scheduleAsyncCompletion = null,
            Action<Exception>? reportUnhandledException = null
        )
        {
            _store = new ObservableStore<TState, TIntent, NoEffect>(
                update: (state, intent) => update(state, intent),
                initialState,
                scheduleAsyncCompletion,
                reportUnhandledException
            );
        }
        #endregion

        #region IObservableStore<TState, TIntent> Interface
        public ObservableProperty<TState> State => _store.State;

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
