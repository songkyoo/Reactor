#nullable enable

using System;
using System.Collections.Generic;
using System.Runtime.ExceptionServices;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace Macaron.Reactor
{
    public sealed partial class Store<TState, TIntent, TEffect> : IStore<TState, TIntent, TEffect>, IDisposable
        where TState : notnull
        where TIntent : notnull
        where TEffect : notnull
    {

        #region Static
        private static InvalidOperationException WrapUnhandledCancellation(
            OperationCanceledException operationCanceledException
        )
        {
            // UniTask는 기본 설정에서 취소 예외를 보고하지 않는다. Store의 실패가 누락되지 않도록 예외를 감싼다.
            return new InvalidOperationException(
                message: "An asynchronous command was canceled while the store was still active.",
                innerException: operationCanceledException
            );
        }
        #endregion

        #region Fields
        private readonly UpdateHandler _updateHandler;
        private readonly Action<Action>? _scheduleAsyncCompletion;
        private readonly Action<Exception>? _reportCleanupFailure;

        private readonly int _ownerThreadId;
        private readonly CancellationTokenSource _cancellationTokenSource;
        private readonly CancellationToken _cancellationToken;

        private bool _isDispatching;
        private int _stateSubscriptionDepth;

        private bool _isFaulted;
        private bool _isDisposing;
        private bool _isDisposed;

        private TState _state;
        private readonly Queue<DispatchItem> _pendingItems;
        private readonly Queue<TEffect> _pendingEffects;
        #endregion

        #region Properties
        private bool IsDispatchBlocked => _isDispatching || _stateSubscriptionDepth != 0;
        #endregion

        #region Events
        internal event Action? Disposed;
        #endregion

        #region Constructors
        public Store(
            Func<TState, TIntent, TransitionResult<TState, TEffect>> update,
            TState initialState,
            Action<Action>? scheduleAsyncCompletion = null,
            Action<Exception>? reportCleanupFailure = null
        ) : this(
            updateHandler: new UpdateHandler(update),
            initialState,
            scheduleAsyncCompletion,
            reportCleanupFailure
        )
        {
        }

        public Store(
            Update<TState, TIntent, TEffect> update,
            TState initialState,
            Action<Action>? scheduleAsyncCompletion = null,
            Action<Exception>? reportCleanupFailure = null
        ) : this(
            updateHandler: new UpdateHandler(update),
            initialState,
            scheduleAsyncCompletion,
            reportCleanupFailure
        )
        {
        }

        private Store(
            UpdateHandler updateHandler,
            TState initialState,
            Action<Action>? scheduleAsyncCompletion = null,
            Action<Exception>? reportCleanupFailure = null
        )
        {
            _updateHandler = updateHandler;
            _scheduleAsyncCompletion = scheduleAsyncCompletion;
            _reportCleanupFailure = reportCleanupFailure;

            _ownerThreadId = Environment.CurrentManagedThreadId;
            _cancellationTokenSource = new CancellationTokenSource();
            _cancellationToken = _cancellationTokenSource.Token;

            _state = initialState;
            _pendingItems = new Queue<DispatchItem>(capacity: 1);
            _pendingEffects = new Queue<TEffect>();
        }
        #endregion

        #region IStore<TState, TIntent, TEffect> Interface
        public TState CurrentState => _state;

        public event Action<TState>? StateCommitted;

        public event Action<TEffect>? EffectEmitted;

        public void Dispatch(TIntent intent)
        {
            EnsureOwnerThread(nameof(Dispatch));
            ThrowIfDisposed();

            _pendingItems.Enqueue(intent);
            DrainDispatchQueue();
        }
        #endregion

        #region IDisposable Interface
        public void Dispose()
        {
            EnsureOwnerThread(nameof(Dispose));

            if (_isDispatching)
            {
                throw new InvalidOperationException("The store cannot be disposed while it is processing a dispatch.");
            }

            if (IsDisposingOrDisposed())
            {
                return;
            }

            _isDisposing = true;
            _pendingItems.Clear();

            Exception? cancellationFailure = null;
            Exception? disposalNotificationFailure = null;

            try
            {
                _cancellationTokenSource.Cancel();
            }
            catch (Exception exception)
            {
                cancellationFailure = exception;
            }
            finally
            {
                _cancellationTokenSource.Dispose();

                _isDisposing = false;
                _isDisposed = true;

                StateCommitted = null;
                EffectEmitted = null;

                var disposed = Disposed;

                Disposed = null;

                try
                {
                    disposed?.Invoke();
                }
                catch (Exception exception)
                {
                    disposalNotificationFailure = exception;
                }
            }

            if (cancellationFailure is not null && disposalNotificationFailure is not null)
            {
                throw new AggregateException(
                    "Store cancellation and disposal notification both failed.",
                    cancellationFailure,
                    disposalNotificationFailure
                );
            }

            if ((cancellationFailure ?? disposalNotificationFailure) is { } failure)
            {
                ExceptionDispatchInfo.Capture(failure).Throw();
            }
        }
        #endregion

        #region Methods
        internal void BeginStateSubscription()
        {
            EnsureOwnerThread("State subscription");

            _stateSubscriptionDepth++;
        }

        internal void EndStateSubscription()
        {
            _stateSubscriptionDepth--;

            if (!IsDisposingOrDisposed() && (_pendingItems.Count != 0 || _isFaulted))
            {
                DrainDispatchQueue();
            }
        }

        private void DispatchCore(Cmd<TState, TEffect> cmd)
        {
            ThrowIfDisposed();

            if (cmd.IsNone)
            {
                return;
            }

            _pendingItems.Enqueue(cmd);
            DrainDispatchQueue();
        }

        private void DrainDispatchQueue()
        {
            if (IsDispatchBlocked)
            {
                return;
            }

            Exception? dispatchFailure = null;

            _isDispatching = true;

            try
            {
                while (!_isFaulted && _pendingItems.TryDequeue(out var item))
                {
                    var currentState = _state;

                    if (item.IsIntentOrSyncCmd)
                    {
                        var effects = new Effects<TEffect>(_pendingEffects);
                        TransitionResult<TState, TEffect> result;

                        if (item.IsIntent)
                        {
                            var intent = (TIntent)item;

                            result = _updateHandler.Handle(currentState, intent, effects);
                        }
                        else
                        {
                            var cmd = (Cmd<TState, TEffect>)item;

                            result = cmd.Tag switch
                            {
                                Cmd.StateActionTag => InvokeAction(cmd, currentState),
                                Cmd.EffectActionTag => InvokeStateAction(cmd, currentState, effects),
                                Cmd.StateTransitionTag => InvokeStateTransition(cmd, currentState),
                                Cmd.EffectTransitionTag => InvokeEffectTransition(cmd, currentState, effects),
                                _ => throw new InvalidOperationException(
                                    $"Cannot execute a synchronous command with tag {cmd.Tag}."
                                ),
                            };
                        }

                        if (result.TryGetNextState(out var nextState))
                        {
                            _state = nextState;

                            StateCommitted?.Invoke(_state);
                        }

                        if (result.NextCommand is { IsNone: false } nextCmd)
                        {
                            _pendingItems.Enqueue(nextCmd);
                        }

                        while (_pendingEffects.TryDequeue(out var effect))
                        {
                            EffectEmitted?.Invoke(effect);
                        }
                    }
                    else if (item.IsCmd)
                    {
                        var cmd = (Cmd<TState, TEffect>)item;
                        var asyncTransition = cmd.Tag switch
                        {
                            Cmd.StateAsyncOperationTag => InvokeStateAsyncOperation(
                                cmd,
                                currentState,
                                _cancellationToken
                            ),
                            Cmd.EffectAsyncOperationTag => InvokeEffectAsyncOperation(
                                cmd,
                                currentState,
                                _cancellationToken
                            ),
                            _ => throw new InvalidOperationException(
                                $"Cannot execute an asynchronous command with tag {cmd.Tag}."
                            ),
                        };

                        asyncTransition.Forget();
                    }
                    else
                    {
                        throw new InvalidOperationException(
                            "The dispatch queue contains an item that is neither an intent nor a command."
                        );
                    }
                }
            }
            catch (Exception exception)
            {
                _isFaulted = true;
                dispatchFailure = exception;
            }
            finally
            {
                _isDispatching = false;
            }

            if (!_isFaulted)
            {
                return;
            }

            _pendingItems.Clear();
            _pendingEffects.Clear();

            var failure = CleanUpFaultedStore(dispatchFailure) ?? dispatchFailure;

            if (failure is null)
            {
                return;
            }

            if (dispatchFailure is null)
            {
                // 큐를 처리하는 동안 비동기 실패는 이미 UniTask에 전달됐으므로 정리 중 발생한 실패만 보고한다.
                UniTask.FromException(failure).Forget();

                return;
            }

            ExceptionDispatchInfo.Capture(failure).Throw();
        }

        private TransitionResult<TState, TEffect> InvokeAction(Cmd<TState, TEffect> cmd, TState state)
        {
            var action = cmd.Get<Action<TState>>();

            action(state);

            return TransitionResult<TState, TEffect>.None;
        }

        private TransitionResult<TState, TEffect> InvokeStateAction(
            Cmd<TState, TEffect> cmd,
            TState state,
            Effects<TEffect> effects
        )
        {
            var action = cmd.Get<StateAction<TState, TEffect>>();

            action(state, effects);

            return TransitionResult<TState, TEffect>.None;
        }

        private TransitionResult<TState, TEffect> InvokeStateTransition(Cmd<TState, TEffect> cmd, TState state)
        {
            var transition = cmd.Get<Transition<TState>>();

            return transition(state);
        }

        private TransitionResult<TState, TEffect> InvokeEffectTransition(
            Cmd<TState, TEffect> cmd,
            TState state,
            Effects<TEffect> effects
        )
        {
            var transition = cmd.Get<Transition<TState, TEffect>>();

            return transition(state, effects);
        }

        private UniTask InvokeStateAsyncOperation(
            Cmd<TState, TEffect> cmd,
            TState state,
            CancellationToken cancellationToken
        )
        {
            var operation = cmd.Get<AsyncOperation<TState>>();

            Cmd<TState> nextCmd;

            try
            {
                var task = operation(state, cancellationToken);

                if (!task.Status.IsCompleted())
                {
                    return AwaitStateAsyncOperation(task);
                }

                nextCmd = task.GetAwaiter().GetResult();
            }
            catch (OperationCanceledException operationCanceledException)
            {
                throw WrapUnhandledCancellation(operationCanceledException);
            }

            DispatchCore(nextCmd);

            return UniTask.CompletedTask;
        }

        private UniTask InvokeEffectAsyncOperation(
            Cmd<TState, TEffect> cmd,
            TState state,
            CancellationToken cancellationToken
        )
        {
            var operation = cmd.Get<AsyncOperation<TState, TEffect>>();

            Cmd<TState, TEffect> nextCmd;

            try
            {
                var task = operation(state, cancellationToken);

                if (!task.Status.IsCompleted())
                {
                    return AwaitEffectAsyncOperation(task);
                }

                nextCmd = task.GetAwaiter().GetResult();
            }
            catch (OperationCanceledException operationCanceledException)
            {
                throw WrapUnhandledCancellation(operationCanceledException);
            }

            DispatchCore(nextCmd);

            return UniTask.CompletedTask;
        }

        private async UniTask AwaitStateAsyncOperation(UniTask<Cmd<TState>> task)
        {
            Cmd<TState, TEffect> nextCmd = default;
            Exception? operationFailure = null;

            try
            {
                nextCmd = await task;
            }
            catch (Exception exception)
            {
                operationFailure = exception;
            }

            ResumeAsyncOperation(nextCmd, operationFailure);
        }

        private async UniTask AwaitEffectAsyncOperation(UniTask<Cmd<TState, TEffect>> task)
        {
            Cmd<TState, TEffect> nextCmd = default;
            Exception? operationFailure = null;

            try
            {
                nextCmd = await task;
            }
            catch (Exception exception)
            {
                operationFailure = exception;
            }

            ResumeAsyncOperation(nextCmd, operationFailure);
        }

        private void ResumeAsyncOperation(Cmd<TState, TEffect> nextCmd, Exception? operationFailure)
        {
            if (operationFailure is OperationCanceledException operationCanceledException)
            {
                // 작업은 연결된 토큰을 사용할 수 있으므로 예외에 담긴 토큰 대신 Store의 취소 여부를 확인한다.
                if (_cancellationToken.IsCancellationRequested)
                {
                    return;
                }

                operationFailure = WrapUnhandledCancellation(operationCanceledException);
            }

            if (_scheduleAsyncCompletion is { } schedule)
            {
                // 스케줄러가 있을 때만 콜백을 생성하도록 블록 안에서 완료 결과를 캡처한다.
                var completion = (nextCmd, operationFailure);
                var completionClaimed = 0;

                try
                {
                    schedule(CompleteScheduledOperation);
                }
                catch (Exception schedulingFailure)
                {
                    // 스케줄러가 예외를 던진 뒤에도 등록된 콜백이 실행될 수 있다.
                    // 완료 콜백과 스케줄링 예외 처리 중 먼저 완료를 맡은 쪽만 작업 결과를 처리한다.
                    var completionWasPending = Interlocked.Exchange(ref completionClaimed, 1) == 0;

                    if (completionWasPending && operationFailure is not null)
                    {
                        throw new AggregateException(
                            "The asynchronous command failed, and scheduling its completion also failed.",
                            operationFailure,
                            schedulingFailure
                        );
                    }

                    throw;
                }

                #region Local Functions
                void CompleteScheduledOperation()
                {
                    // ReSharper disable once AccessToModifiedClosure
                    if (Interlocked.Exchange(ref completionClaimed, 1) != 0)
                    {
                        return;
                    }

                    try
                    {
                        CompleteAsyncOperation(completion.nextCmd, completion.operationFailure);
                    }
                    catch (Exception exception)
                    {
                        UniTask.FromException(exception).Forget();
                    }
                }
                #endregion
            }
            else
            {
                CompleteAsyncOperation(nextCmd, operationFailure);
            }
        }

        private void CompleteAsyncOperation(Cmd<TState, TEffect> nextCmd, Exception? operationFailure)
        {
            EnsureOwnerThread("Async command completion", operationFailure);

            if (IsDisposingOrDisposed())
            {
                return;
            }

            if (operationFailure is null)
            {
                try
                {
                    DispatchCore(nextCmd);
                }
                catch (OperationCanceledException exception)
                {
                    // UniTask는 기본 설정에서 OperationCanceledException을 미처리 예외로 보고하지 않는다.
                    // 후속 명령을 디스패치하다 발생한 예외를 보고할 수 있도록 InvalidOperationException으로 감싼다.
                    throw new InvalidOperationException(
                        "Dispatch failed with a cancellation exception while processing an asynchronous command result.",
                        exception
                    );
                }

                return;
            }

            _isFaulted = true;

            // 디스패치 중이나 상태 구독을 등록하는 중에 비동기 작업이 실패하면
            // 디스패치 큐를 처리하는 경로에서 Store를 정리한다.
            if (!IsDispatchBlocked && CleanUpFaultedStore(operationFailure) is { } combinedFailure)
            {
                throw combinedFailure;
            }

            ExceptionDispatchInfo.Capture(operationFailure).Throw();
        }

        private void EnsureOwnerThread(string operation, Exception? operationFailure = null)
        {
            var currentThreadId = Environment.CurrentManagedThreadId;

            if (currentThreadId != _ownerThreadId)
            {
                throw new InvalidOperationException(
                    $"{operation} must run on the thread that created the store. " +
                    $"The expected thread ID is {_ownerThreadId}, and the current thread ID is {currentThreadId}.",
                    operationFailure
                );
            }
        }

        private bool IsDisposingOrDisposed()
        {
            return _isDisposing || _isDisposed;
        }

        private void ThrowIfDisposed()
        {
            if (IsDisposingOrDisposed())
            {
                throw new ObjectDisposedException(nameof(Store<TState, TIntent, TEffect>));
            }
        }

        private AggregateException? CleanUpFaultedStore(Exception? originalFailure)
        {
            Debug.Assert(_isFaulted, "Fault cleanup requires a faulted store.");

            try
            {
                Dispose();
            }
            catch (Exception cleanupException)
            {
                // 원래 실패가 호출자나 UniTask 스케줄러에 전달되도록 정리 예외는 별도로 보고한다.
                try
                {
                    if (_reportCleanupFailure is { } report)
                    {
                        report(cleanupException);
                    }
                    else
                    {
                        Debug.LogException(cleanupException);
                    }
                }
                catch (Exception reportingException)
                {
                    const string message = "Store cleanup failed, and reporting the cleanup failure also failed.";

                    return originalFailure is null
                        ? new AggregateException(message, cleanupException, reportingException)
                        : new AggregateException(message, originalFailure, cleanupException, reportingException);
                }
            }

            return null;
        }
        #endregion
    }
}
