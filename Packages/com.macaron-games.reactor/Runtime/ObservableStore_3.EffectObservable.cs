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
                // 구독을 등록할 때와 완료 시 Subject 참조를 지울 때는 같은 락을 사용한다.
                // 이펙트 발행과 완료는 Store의 소유 스레드에서 실행되며 Store는 발행 중 폐기를 막는다.
                // 따라서 이펙트를 발행할 때는 락 없이 Subject를 읽을 수 있다.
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
