#nullable enable

using System;
using R3;

namespace Macaron.Reactor
{
    public sealed partial class ObservableStore<TState, TIntent, TEffect>
        : IObservableStore<TState, TIntent, TEffect>, IDisposable
        where TState : notnull
        where TIntent : notnull
        where TEffect : notnull
    {
        #region Fields
        private readonly Store<TState, TIntent, TEffect> _store;
        private readonly StateProperty _state;
        private readonly EffectObservable _effects;
        #endregion

        #region Constructors
        public ObservableStore(
            Func<TState, TIntent, TransitionResult<TState, TEffect>> update,
            TState initialState,
            Action<Action>? scheduleAsyncCompletion = null,
            Action<Exception>? reportCleanupFailure = null
        ) : this(new Store<TState, TIntent, TEffect>(
            update,
            initialState,
            scheduleAsyncCompletion,
            reportCleanupFailure
        ))
        {
        }

        public ObservableStore(
            Func<TState, TIntent, Action<TEffect>, TransitionResult<TState, TEffect>> update,
            TState initialState,
            Action<Action>? scheduleAsyncCompletion = null,
            Action<Exception>? reportCleanupFailure = null
        ) : this(new Store<TState, TIntent, TEffect>(
            update,
            initialState,
            scheduleAsyncCompletion,
            reportCleanupFailure
        ))
        {
        }

        private ObservableStore(Store<TState, TIntent, TEffect> store)
        {
            _store = store;
            _state = new StateProperty(store);
            _effects = new EffectObservable();

            _store.StateCommitted += _state.Publish;
            _store.EffectEmitted += _effects.Publish;
            _store.Disposed += CompleteStreams;
        }
        #endregion

        #region IObservableStore<TState, TIntent, TEffect> Interface
        public ObservableProperty<TState> State => _state;

        public Observable<TEffect> Effects => _effects;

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

        #region Methods
        private void CompleteStreams()
        {
            _store.StateCommitted -= _state.Publish;
            _store.EffectEmitted -= _effects.Publish;

            try
            {
                _state.Complete();
            }
            finally
            {
                _effects.Complete();
            }
        }
        #endregion
    }
}
