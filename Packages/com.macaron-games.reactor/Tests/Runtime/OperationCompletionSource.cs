#nullable enable

using System;
using System.Threading;

#if REACTOR_UNITASK
using Cysharp.Threading.Tasks;
#elif REACTOR_AWAITABLE
using UnityEngine;
#else
using System.Threading.Tasks;
#endif

namespace Macaron.Reactor.Tests
{
    internal sealed class OperationCompletionSource<T>
    {
#if REACTOR_UNITASK
        private readonly UniTaskCompletionSource<T> _source = new();

        public UniTask<T> Task => _source.Task;

        public bool TrySetCanceled(CancellationToken token = default) => _source.TrySetCanceled(token);
#elif REACTOR_AWAITABLE
        private readonly AwaitableCompletionSource<T> _source = new();

        public Awaitable<T> Task => _source.Awaitable;

        public bool TrySetCanceled(CancellationToken token = default)
        {
            // AwaitableCompletionSource의 취소 메서드는 토큰을 받지 않는다.
            return token.CanBeCanceled
                ? _source.TrySetException(new OperationCanceledException(token))
                : _source.TrySetCanceled();
        }
#else
        private readonly TaskCompletionSource<T> _source = new();

        public ValueTask<T> Task => new(_source.Task);

        public bool TrySetCanceled(CancellationToken token = default) => _source.TrySetCanceled(token);
#endif

        public bool TrySetResult(T result) => _source.TrySetResult(result);

        public bool TrySetException(Exception exception) => _source.TrySetException(exception);

        public static OperationCompletionSource<T> FromResult(T result)
        {
            var source = new OperationCompletionSource<T>();
            source.TrySetResult(result);

            return source;
        }

        public static OperationCompletionSource<T> FromException(Exception exception)
        {
            var source = new OperationCompletionSource<T>();
            source.TrySetException(exception);

            return source;
        }

        public static OperationCompletionSource<T> FromCanceled(CancellationToken token)
        {
            var source = new OperationCompletionSource<T>();
            source.TrySetCanceled(token);

            return source;
        }
    }
}
