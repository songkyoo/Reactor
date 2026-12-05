#nullable enable

using System;
using R3;

namespace Macaron.Reactor
{
    partial class ObservableStore<TState, TIntent, TEffect>
    {
        private sealed class StateProperty : ObservableProperty<TState>
        {
            #region Fields
            private readonly Store<TState, TIntent, TEffect> _store;
            private Subject<TState>? _commits = new();
            #endregion

            #region Constructors
            public StateProperty(Store<TState, TIntent, TEffect> store)
            {
                _store = store;
            }
            #endregion

            #region Overrides
            public override TState CurrentValue => _store.CurrentState;

            protected override IDisposable SubscribeCore(Observer<TState> observer)
            {
                // 현재 값을 받은 콜백에서 요청한 작업은 구독자 등록을 마친 뒤 처리한다.
                _store.BeginStateSubscription();

                IDisposable? subscription = null;

                try
                {
                    try
                    {
                        observer.OnNext(CurrentValue);

                        // 현재 값을 전달하는 동안 콜백이 Store를 폐기할 수 있다.
                        if (_commits is { } commits)
                        {
                            subscription = commits.Subscribe(observer.Wrap());
                        }
                        else
                        {
                            observer.OnCompleted();
                        }
                    }
                    finally
                    {
                        _store.EndStateSubscription();
                    }

                    return subscription ?? Disposable.Empty;
                }
                catch
                {
                    subscription?.Dispose();

                    throw;
                }
            }
            #endregion

            #region Methods
            public void Publish(TState state)
            {
                // Subject는 발행이 시작된 뒤 등록된 구독자에게 진행 중인 커밋을 전달하지 않는다.
                _commits?.OnNext(state);
            }

            public void Complete()
            {
                var commits = _commits;

                _commits = null;

                commits?.Dispose();
            }
            #endregion
        }
    }
}
