#nullable enable

using System;

namespace Macaron.Reactor
{
    /// <include file="../Documentation~/Macaron.Reactor.xml" path="doc/members/member[@name='T:Macaron.Reactor.Store`2']/*" />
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
        /// <include file="../Documentation~/Macaron.Reactor.xml" path="doc/members/member[@name='M:Macaron.Reactor.Store`2.#ctor(System.Func{`0,`1,Macaron.Reactor.TransitionResult{`0}},`0,System.Action{System.Action},System.Action{System.Exception})']/*" />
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

        #region Properties
        /// <include file="../Documentation~/Macaron.Reactor.xml" path="doc/members/member[@name='P:Macaron.Reactor.Store`2.CanDispose']/*" />
        public bool CanDispose => _store.CanDispose;
        #endregion

        #region IStore<TState, TIntent> Interface
        /// <include file="../Documentation~/Macaron.Reactor.xml" path="doc/members/member[@name='P:Macaron.Reactor.Store`2.IsFaulted']/*" />
        public bool IsFaulted => _store.IsFaulted;

        /// <include file="../Documentation~/Macaron.Reactor.xml" path="doc/members/member[@name='P:Macaron.Reactor.Store`2.CurrentState']/*" />
        public TState CurrentState => _store.CurrentState;

        /// <include file="../Documentation~/Macaron.Reactor.xml" path="doc/members/member[@name='E:Macaron.Reactor.Store`2.StateCommitted']/*" />
        public event Action<TState>? StateCommitted
        {
            add => _store.StateCommitted += value;
            remove => _store.StateCommitted -= value;
        }

        /// <include file="../Documentation~/Macaron.Reactor.xml" path="doc/members/member[@name='M:Macaron.Reactor.Store`2.Dispatch(`1)']/*" />
        public void Dispatch(TIntent intent)
        {
            _store.Dispatch(intent);
        }
        #endregion

        #region IDisposable Interface
        /// <include file="../Documentation~/Macaron.Reactor.xml" path="doc/members/member[@name='M:Macaron.Reactor.Store`2.Dispose']/*" />
        public void Dispose()
        {
            _store.Dispose();
        }
        #endregion
    }
}
