#nullable enable

using System;
using R3;

namespace Macaron.Reactor
{
    partial class ObservableStore<TState, TIntent, TEffect>
    {
        private sealed class EffectObservable : Observable<TEffect>
        {
            #region Fields
            private readonly object _subscriptionGate = new();
            private Subject<TEffect>? _subject = new();
            #endregion

            #region Overrides
            protected override IDisposable SubscribeCore(Observer<TEffect> observer)
            {
                lock (_subscriptionGate)
                {
                    if (_subject is { } subject)
                    {
                        return subject.Subscribe(observer.Wrap());
                    }
                }

                observer.OnCompleted();

                return Disposable.Empty;
            }
            #endregion

            #region Methods
            public void Publish(TEffect effect)
            {
                // 락은 구독 등록이 끝날 때까지 완료 처리가 Subject 참조를 지우지 않는 것을 보장한다. 발행과 완료는 Store를
                // 소유한 스레드에서 실행되며, Store는 발행 중 폐기를 막기 때문에 이 접근은 락으로 보호하지 않아도 문제가 없다.
                // ReSharper disable once InconsistentlySynchronizedField
                _subject?.OnNext(effect);
            }

            public void Complete()
            {
                Subject<TEffect>? subject;

                lock (_subscriptionGate)
                {
                    subject = _subject;
                    _subject = null;
                }

                // 완료 콜백에서 이펙트를 다시 구독할 수 있으므로 락을 해제한 뒤 폐기한다.
                subject?.Dispose();
            }
            #endregion
        }
    }
}
