#nullable enable

using System;
using R3;

namespace Macaron.Reactor
{
    /// <include file="../Documentation~/Macaron.Reactor.R3.xml" path="doc/members/member[@name='T:Macaron.Reactor.ObservableStore`3']/*" />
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
        /// <include file="../Documentation~/Macaron.Reactor.R3.xml" path="doc/members/member[@name='M:Macaron.Reactor.ObservableStore`3.#ctor(System.Func{`0,`1,Macaron.Reactor.TransitionResult{`0,`2}},`0,System.Action{System.Action},System.Action{System.Exception})']/*" />
        public ObservableStore(
            Func<TState, TIntent, TransitionResult<TState, TEffect>> update,
            TState initialState,
            Action<Action>? scheduleAsyncCompletion = null,
            Action<Exception>? reportUnhandledException = null
        ) : this(new Store<TState, TIntent, TEffect>(
            update,
            initialState,
            scheduleAsyncCompletion,
            reportUnhandledException
        ))
        {
        }

        /// <include file="../Documentation~/Macaron.Reactor.R3.xml" path="doc/members/member[@name='M:Macaron.Reactor.ObservableStore`3.#ctor(Macaron.Reactor.Update{`0,`1,`2},`0,System.Action{System.Action},System.Action{System.Exception})']/*" />
        public ObservableStore(
            Update<TState, TIntent, TEffect> update,
            TState initialState,
            Action<Action>? scheduleAsyncCompletion = null,
            Action<Exception>? reportUnhandledException = null
        ) : this(new Store<TState, TIntent, TEffect>(
            update,
            initialState,
            scheduleAsyncCompletion,
            reportUnhandledException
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

        #region Properties
        /// <include file="../Documentation~/Macaron.Reactor.R3.xml" path="doc/members/member[@name='P:Macaron.Reactor.ObservableStore`3.CanDispose']/*" />
        public bool CanDispose => _store.CanDispose;
        #endregion

        #region IObservableStore<TState, TIntent, TEffect> Interface
        /// <include file="../Documentation~/Macaron.Reactor.R3.xml" path="doc/members/member[@name='P:Macaron.Reactor.ObservableStore`3.IsFaulted']/*" />
        public bool IsFaulted => _store.IsFaulted;

        /// <include file="../Documentation~/Macaron.Reactor.R3.xml" path="doc/members/member[@name='P:Macaron.Reactor.ObservableStore`3.State']/*" />
        public ObservableProperty<TState> State => _state;

        /// <include file="../Documentation~/Macaron.Reactor.R3.xml" path="doc/members/member[@name='P:Macaron.Reactor.ObservableStore`3.Effects']/*" />
        public Observable<TEffect> Effects => _effects;

        /// <include file="../Documentation~/Macaron.Reactor.R3.xml" path="doc/members/member[@name='M:Macaron.Reactor.ObservableStore`3.Dispatch(`1)']/*" />
        public void Dispatch(TIntent intent)
        {
            _store.Dispatch(intent);
        }
        #endregion

        #region IDisposable Interface
        /// <include file="../Documentation~/Macaron.Reactor.R3.xml" path="doc/members/member[@name='M:Macaron.Reactor.ObservableStore`3.Dispose']/*" />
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
