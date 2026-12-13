// ReSharper disable AsyncVoidMethod

#nullable enable

using System;
using System.Collections.Generic;
using System.Runtime.ExceptionServices;
using System.Threading;
using UnityEngine;

#if REACTOR_UNITASK
using Cysharp.Threading.Tasks;
#elif !REACTOR_AWAITABLE
using System.Threading.Tasks;
#endif

namespace Macaron.Reactor
{
    /// <include file="../Documentation~/Macaron.Reactor.xml" path="doc/members/member[@name='T:Macaron.Reactor.Store`3']/*" />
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
            return new InvalidOperationException(
                message: "An asynchronous command was canceled while the store was still active.",
                innerException: operationCanceledException
            );
        }
        #endregion

        #region Fields
        private readonly UpdateHandler _updateHandler;
        private readonly Action<Action>? _scheduleAsyncCompletion;
        private readonly Action<Exception>? _reportUnhandledException;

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
        /// <include file="../Documentation~/Macaron.Reactor.xml" path="doc/members/member[@name='M:Macaron.Reactor.Store`3.#ctor(System.Func{`0,`1,Macaron.Reactor.TransitionResult{`0,`2}},`0,System.Action{System.Action},System.Action{System.Exception})']/*" />
        public Store(
            Func<TState, TIntent, TransitionResult<TState, TEffect>> update,
            TState initialState,
            Action<Action>? scheduleAsyncCompletion = null,
            Action<Exception>? reportUnhandledException = null
        ) : this(
            updateHandler: new UpdateHandler(update),
            initialState,
            scheduleAsyncCompletion,
            reportUnhandledException
        )
        {
        }

        /// <include file="../Documentation~/Macaron.Reactor.xml" path="doc/members/member[@name='M:Macaron.Reactor.Store`3.#ctor(Macaron.Reactor.Update{`0,`1,`2},`0,System.Action{System.Action},System.Action{System.Exception})']/*" />
        public Store(
            Update<TState, TIntent, TEffect> update,
            TState initialState,
            Action<Action>? scheduleAsyncCompletion = null,
            Action<Exception>? reportUnhandledException = null
        ) : this(
            updateHandler: new UpdateHandler(update),
            initialState,
            scheduleAsyncCompletion,
            reportUnhandledException
        )
        {
        }

        private Store(
            UpdateHandler updateHandler,
            TState initialState,
            Action<Action>? scheduleAsyncCompletion = null,
            Action<Exception>? reportUnhandledException = null
        )
        {
            _updateHandler = updateHandler;
            _scheduleAsyncCompletion = scheduleAsyncCompletion;
            _reportUnhandledException = reportUnhandledException;

            _ownerThreadId = Environment.CurrentManagedThreadId;
            _cancellationTokenSource = new CancellationTokenSource();
            _cancellationToken = _cancellationTokenSource.Token;

            _state = initialState;
            _pendingItems = new Queue<DispatchItem>(capacity: 1);
            _pendingEffects = new Queue<TEffect>();
        }
        #endregion

        #region IStore<TState, TIntent, TEffect> Interface
        /// <include file="../Documentation~/Macaron.Reactor.xml" path="doc/members/member[@name='P:Macaron.Reactor.Store`3.CurrentState']/*" />
        public TState CurrentState => _state;

        /// <include file="../Documentation~/Macaron.Reactor.xml" path="doc/members/member[@name='E:Macaron.Reactor.Store`3.StateCommitted']/*" />
        public event Action<TState>? StateCommitted;

        /// <include file="../Documentation~/Macaron.Reactor.xml" path="doc/members/member[@name='E:Macaron.Reactor.Store`3.EffectEmitted']/*" />
        public event Action<TEffect>? EffectEmitted;

        /// <include file="../Documentation~/Macaron.Reactor.xml" path="doc/members/member[@name='M:Macaron.Reactor.Store`3.Dispatch(`1)']/*" />
        public void Dispatch(TIntent intent)
        {
            EnsureOwnerThread(nameof(Dispatch));
            ThrowIfDisposed();

            _pendingItems.Enqueue(intent);
            DrainDispatchQueue();
        }
        #endregion

        #region IDisposable Interface
        /// <include file="../Documentation~/Macaron.Reactor.xml" path="doc/members/member[@name='M:Macaron.Reactor.Store`3.Dispose']/*" />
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

                        switch (cmd.Tag)
                        {
                            case Cmd.StateAsyncOperationTag:
                                InvokeStateAsyncOperation(cmd, currentState, _cancellationToken);
                                break;
                            case Cmd.EffectAsyncOperationTag:
                                InvokeEffectAsyncOperation(cmd, currentState, _cancellationToken);
                                break;
                            default:
                                throw new InvalidOperationException(
                                    $"Cannot execute an asynchronous command with tag {cmd.Tag}."
                                );
                        }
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

            CleanUpFaultedStore();

            if (dispatchFailure is not null)
            {
                ExceptionDispatchInfo.Capture(dispatchFailure).Throw();
            }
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

        private void InvokeStateAsyncOperation(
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
                var awaiter = task.GetAwaiter();

                if (!awaiter.IsCompleted)
                {
#if REACTOR_UNITASK
                    AwaitStateAsyncOperation(task).Forget();
#else
                    AwaitStateAsyncOperation(task);
#endif

                    return;
                }

                nextCmd = awaiter.GetResult();
            }
            catch (OperationCanceledException operationCanceledException)
            {
                throw WrapUnhandledCancellation(operationCanceledException);
            }

            DispatchCore(nextCmd);
        }

        private void InvokeEffectAsyncOperation(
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
                var awaiter = task.GetAwaiter();

                if (!awaiter.IsCompleted)
                {
#if REACTOR_UNITASK
                    AwaitEffectAsyncOperation(task).Forget();
#else
                    AwaitEffectAsyncOperation(task);
#endif

                    return;
                }

                nextCmd = awaiter.GetResult();
            }
            catch (OperationCanceledException operationCanceledException)
            {
                throw WrapUnhandledCancellation(operationCanceledException);
            }

            DispatchCore(nextCmd);
        }

        // 완료를 기다리는 호출자가 없으므로 작업의 성공과 실패를 모두 ResumeAsyncOperation에 전달한다.
#if REACTOR_UNITASK
        private async UniTaskVoid AwaitStateAsyncOperation(UniTask<Cmd<TState>> task)
#elif REACTOR_AWAITABLE
        private async void AwaitStateAsyncOperation(Awaitable<Cmd<TState>> task)
#else
        private async void AwaitStateAsyncOperation(ValueTask<Cmd<TState>> task)
#endif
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

#if REACTOR_UNITASK
        private async UniTaskVoid AwaitEffectAsyncOperation(UniTask<Cmd<TState, TEffect>> task)
#elif REACTOR_AWAITABLE
        private async void AwaitEffectAsyncOperation(Awaitable<Cmd<TState, TEffect>> task)
#else
        private async void AwaitEffectAsyncOperation(ValueTask<Cmd<TState, TEffect>> task)
#endif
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
                        ReportUnhandledException(new AggregateException(
                            "The asynchronous command failed, and scheduling its completion also failed.",
                            operationFailure,
                            schedulingFailure
                        ));

                        return;
                    }

                    ReportUnhandledException(schedulingFailure);
                }

                #region Local Functions
                void CompleteScheduledOperation()
                {
                    // ReSharper disable once AccessToModifiedClosure
                    if (Interlocked.Exchange(ref completionClaimed, 1) != 0)
                    {
                        return;
                    }

                    CompleteAsyncOperation(completion.nextCmd, completion.operationFailure);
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
            try
            {
                EnsureOwnerThread("Async command completion", operationFailure);

                if (IsDisposingOrDisposed())
                {
                    return;
                }

                if (operationFailure is null)
                {
                    DispatchCore(nextCmd);

                    return;
                }
            }
            catch (OperationCanceledException exception)
            {
                // 후속 명령을 실행하다 발생한 취소도 명령 처리 실패로 보고한다.
                ReportUnhandledException(new InvalidOperationException(
                    message: "Dispatch failed with a cancellation exception while processing an asynchronous command result.",
                    innerException: exception
                ));

                return;
            }
            catch (Exception exception)
            {
                ReportUnhandledException(exception);

                return;
            }

            _isFaulted = true;

            // 디스패치나 첫 상태 전달이 진행 중이면 큐 처리를 마칠 때 Store를 정리한다.
            if (!IsDispatchBlocked)
            {
                CleanUpFaultedStore();
            }

            ReportUnhandledException(operationFailure);
        }

        private void EnsureOwnerThread(string operation, Exception? operationFailure = null)
        {
            var currentThreadId = Environment.CurrentManagedThreadId;

            if (currentThreadId != _ownerThreadId)
            {
                throw new InvalidOperationException(
                    message: $"{operation} must run on the thread that created the store. " +
                    $"The expected thread ID is {_ownerThreadId}, and the current thread ID is {currentThreadId}.",
                    innerException: operationFailure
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

        private void CleanUpFaultedStore()
        {
            Debug.Assert(_isFaulted, "Fault cleanup requires a faulted store.");

            try
            {
                Dispose();
            }
            catch (Exception cleanupException)
            {
                ReportUnhandledException(cleanupException);
            }
        }

        private void ReportUnhandledException(Exception exception)
        {
            if (_reportUnhandledException is null)
            {
                Store.UnhandledExceptionHandler(exception);

                return;
            }

            try
            {
                _reportUnhandledException(exception);
            }
            catch (Exception reportingException)
            {
                Store.UnhandledExceptionHandler(new AggregateException(
                    "The store failed to report an unhandled exception.",
                    exception,
                    reportingException
                ));
            }
        }
        #endregion
    }
}
