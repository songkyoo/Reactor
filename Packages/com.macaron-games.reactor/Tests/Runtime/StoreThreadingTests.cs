// ReSharper disable AccessToDisposedClosure

#nullable enable

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
#if UNITY_6000_0_OR_NEWER && !REACTOR_UNITASK && !REACTOR_AWAITABLE
using System.Collections;
using UnityEngine.TestTools;
#endif

using static Macaron.Reactor.Tests.StoreTestContext;
using static Macaron.Reactor.TransitionResult<int, string>;

namespace Macaron.Reactor.Tests
{
    public sealed class StoreThreadingTests
    {
        [Test]
        public void Dispatch_FromAnotherThread_ThrowsBeforeUpdatingState()
        {
            using var store = new Store<int, int, string>(
                update: static (state, intent, _) => Commit(state + intent),
                initialState: 0
            );

            var dispatch = Task.Run(() => store.Dispatch(1));
            var failure = Assert.Throws<InvalidOperationException>(() => dispatch.GetAwaiter().GetResult());

            Assert.That(failure!.Message, Does.StartWith("Dispatch must run on the thread that created the store"));
            Assert.That(store.CurrentState, Is.Zero);
        }

        [Test]
        public void Dispose_FromAnotherThread_ThrowsAndLeavesStoreUsable()
        {
            using var store = new Store<int, int, string>(
                update: static (state, intent, _) => Commit(state + intent),
                initialState: 0
            );

            var canDispose = Task.Run(() => store.CanDispose).GetAwaiter().GetResult();
            var disposal = Task.Run(store.Dispose);
            var failure = Assert.Throws<InvalidOperationException>(() => disposal.GetAwaiter().GetResult());

            store.Dispatch(1);

            Assert.That(canDispose, Is.False);
            Assert.That(store.CanDispose, Is.True);
            Assert.That(store.IsFaulted, Is.False);
            Assert.That(failure!.Message, Does.StartWith("Dispose must run on the thread that created the store"));
            Assert.That(store.CurrentState, Is.EqualTo(1));
        }

        [Test]
        public void Dispatch_OnCreatingWorkerThread_UpdatesState()
        {
            var dispatch = Task.Run(() =>
            {
                using var store = new Store<int, int, string>(
                    update: static (state, intent, _) => Commit(state + intent),
                    initialState: 0
                );

                store.Dispatch(1);

                return store.CurrentState;
            });
            var state = dispatch.GetAwaiter().GetResult();

            Assert.That(state, Is.EqualTo(1));
        }

#if UNITY_6000_0_OR_NEWER && !REACTOR_UNITASK && !REACTOR_AWAITABLE
        [UnityTest]
        public IEnumerator ValueTask_WhenWorkerCompletesTask_ResumesOnCapturedUnityContext()
        {
            var completion = new TaskCompletionSource<Cmd<int>>();
            var operation = Cmd.Defer<int>((_, _) => new ValueTask<Cmd<int>>(completion.Task));
            var followUp = Cmd.Apply<int>(static state => TransitionResult<int>.Commit(state + 10));
            var ownerThread = Environment.CurrentManagedThreadId;
            var commitThreads = new List<int>();
            var scheduled = new ConcurrentQueue<Action>();
            using var store = new Store<int, int>(
                update: (state, intent) => TransitionResult<int>.Commit(state + intent, then: operation),
                initialState: 0,
                scheduleAsyncCompletion: scheduled.Enqueue
            );
            store.StateCommitted += _ => commitThreads.Add(Environment.CurrentManagedThreadId);

            store.Dispatch(1);
            Task.Run(() => completion.SetResult(followUp)).GetAwaiter().GetResult();

            Assert.That(store.CurrentState, Is.EqualTo(1));

            yield return null;
            yield return null;

            Assert.That(store.CurrentState, Is.EqualTo(11));
            Assert.That(scheduled, Is.Empty);
            Assert.That(commitThreads, Is.EqualTo(new[] { ownerThread, ownerThread }));
        }
#endif

        [TestCase(false, TestName = "AsyncCompletion_FromAnotherThread_ReportsViolationBeforeApplyingFollowUp")]
        [TestCase(true, TestName = "AsyncCompletion_WithSchedulerOnWrongThread_ReportsViolationBeforeApplyingFollowUp")]
        public void AsyncCompletion_FromAnotherThread_ReportsViolationBeforeApplyingFollowUp(bool withScheduler)
        {
            var completionSource = new OperationCompletionSource<Cmd<int>>();
            var operation = Cmd.Defer<int>((_, _) => completionSource.Task);
            var followUp = Cmd.Apply<int>(static state => TransitionResult<int>.Commit(state + 10));
            Action<Action>? scheduler = withScheduler ? static callback => callback() : null;
            var reported = new List<Exception>();
            using var store = new Store<int, int, string>(
                update: (state, intent, _) => Commit(state + intent, then: operation),
                initialState: 0,
                scheduleAsyncCompletion: scheduler,
                reportUnhandledException: reported.Add
            );

            DispatchWithoutSynchronizationContext(store, 1);

            Task.Run(() => completionSource.TrySetResult(followUp)).GetAwaiter().GetResult();

            Assert.That(reported, Has.Count.EqualTo(1));
            Assert.That(reported[0], Is.TypeOf<InvalidOperationException>());
            Assert.That(
                reported[0].Message,
                Does.StartWith("Async command completion must run on the thread that created the store")
            );
            Assert.That(store.CurrentState, Is.EqualTo(1));
            Assert.That(store.IsFaulted, Is.True);
            Assert.Throws<InvalidOperationException>(() => store.Dispatch(2));
        }

        [Test]
        public void AsyncFailure_FromAnotherThread_FaultsStoreAndReportsOriginalFailure()
        {
            var completionSource = new OperationCompletionSource<Cmd<int, string>>();
            var operation = Cmd.Defer<int, string>((_, _) => completionSource.Task);
            var failure = new ApplicationException("Operation failed on a worker thread.");
            var reported = new List<Exception>();
            using var store = new Store<int, int, string>(
                update: (state, intent, _) =>
                {
                    return Commit(
                        nextState: state + intent,
                        then: intent == 1 ? operation : Cmd<int, string>.None
                    );
                },
                initialState: 0,
                reportUnhandledException: reported.Add
            );

            DispatchWithoutSynchronizationContext(store, 1);

            Task.Run(() => completionSource.TrySetException(failure)).GetAwaiter().GetResult();

            Assert.That(reported, Is.EqualTo(new[] { failure }));
            Assert.That(store.IsFaulted, Is.True);
            Assert.That(store.CurrentState, Is.EqualTo(1));
            Assert.Throws<InvalidOperationException>(() => store.Dispatch(2));
        }

        [Test]
        public void AsyncFailure_WhileOwnerIsUpdating_RejectsReentryAndDiscardsUpdate()
        {
            var completion = new OperationCompletionSource<Cmd<int>>();
            var failure = new ApplicationException("Worker failed.");
            var reported = new ConcurrentQueue<Exception>();
            var disposalChecks = new ConcurrentQueue<bool>();
            var operation = Cmd.Defer<int>((_, _) => completion.Task);
            Store<int, int, string> owner = null!;
            using var store = new Store<int, int, string>(
                update: (_, intent) =>
                {
                    if (intent == 1)
                    {
                        return Then(operation);
                    }

                    Task.Run(() => completion.TrySetException(failure)).GetAwaiter().GetResult();
                    Assert.Throws<InvalidOperationException>(() => owner.Dispatch(3));

                    return Commit(intent);
                },
                initialState: 0,
                reportUnhandledException: exception =>
                {
                    disposalChecks.Enqueue(owner.CanDispose);
                    reported.Enqueue(exception);
                }
            );
            owner = store;

            DispatchWithoutSynchronizationContext(store, 1);
            store.Dispatch(2);

            Assert.That(reported, Is.EqualTo(new[] { failure }));
            Assert.That(disposalChecks, Is.EqualTo(new[] { false }));
            Assert.That(store.CurrentState, Is.Zero);
            Assert.That(store.IsFaulted, Is.True);
            Assert.That(store.CanDispose, Is.True);
        }

        [Test]
        public void AsyncSuccess_WithNoFollowUpOnWorker_SkipsSchedulingAndThreadCheck()
        {
            var completion = new OperationCompletionSource<Cmd<int>>();
            var scheduled = new ConcurrentQueue<Action>();
            var reported = new List<Exception>();
            using var store = new Store<int, int, string>(
                update: (_, intent) => intent == 1 ? Then((_, _) => completion.Task) : Commit(intent),
                initialState: 0,
                scheduleAsyncCompletion: scheduled.Enqueue,
                reportUnhandledException: reported.Add
            );

            DispatchWithoutSynchronizationContext(store, 1);
            Task.Run(() => completion.TrySetResult(Cmd<int>.None)).GetAwaiter().GetResult();
            store.Dispatch(2);

            Assert.That(scheduled, Is.Empty);
            Assert.That(reported, Is.Empty);
            Assert.That(store.IsFaulted, Is.False);
            Assert.That(store.CurrentState, Is.EqualTo(2));
        }

        [Test]
        public void AsyncSuccess_AfterWorkerFailure_DoesNotScheduleFollowUp()
        {
            var first = new OperationCompletionSource<Cmd<int>>();
            var second = new OperationCompletionSource<Cmd<int>>();
            var failure = new ApplicationException("Worker failed.");
            var followUp = Cmd.Apply<int>(state => TransitionResult<int>.Commit(state + 1));
            var scheduled = new ConcurrentQueue<Action>();
            var reported = new List<Exception>();
            using var store = new Store<int, int, string>(
                update: (_, intent) => Then((_, _) => intent == 1 ? first.Task : second.Task),
                initialState: 0,
                scheduleAsyncCompletion: scheduled.Enqueue,
                reportUnhandledException: reported.Add
            );

            DispatchWithoutSynchronizationContext(store, 1);
            DispatchWithoutSynchronizationContext(store, 2);
            Task.Run(() => first.TrySetException(failure)).GetAwaiter().GetResult();
            Task.Run(() => second.TrySetResult(followUp)).GetAwaiter().GetResult();

            Assert.That(scheduled, Has.Count.EqualTo(1));
            Assert.That(scheduled.TryDequeue(out var callback), Is.True);

            callback!();

            Assert.That(reported, Is.EqualTo(new[] { failure }));
            Assert.That(store.CurrentState, Is.Zero);
        }

        [Test]
        public void AsyncFailure_WhenDisposedBeforeScheduledReport_StillReportsFailureOnce()
        {
            var completion = new OperationCompletionSource<Cmd<int>>();
            var failure = new ApplicationException("Pending operation failed.");
            var scheduled = new ConcurrentQueue<Action>();
            var reported = new List<Exception>();
            var store = new Store<int, int, string>(
                update: (_, _) => Then((_, _) => completion.Task),
                initialState: 0,
                scheduleAsyncCompletion: scheduled.Enqueue,
                reportUnhandledException: reported.Add
            );

            DispatchWithoutSynchronizationContext(store, 1);
            Task.Run(() => completion.TrySetException(failure)).GetAwaiter().GetResult();

            Assert.That(store.IsFaulted, Is.True);
            Assert.That(store.CanDispose, Is.True);
            Assert.That(reported, Is.Empty);

            store.Dispose();

            Assert.That(store.IsFaulted, Is.False);
            Assert.That(store.CanDispose, Is.False);
            Assert.That(scheduled.TryDequeue(out var callback), Is.True);

            callback!();
            callback();

            Assert.That(reported, Is.EqualTo(new[] { failure }));
            Assert.Throws<ObjectDisposedException>(() => store.Dispatch(2));
        }

        [Test]
        public void AsyncFailure_WhenWorkerCompletesAfterDispose_DoesNotScheduleOrReport()
        {
            var completion = new OperationCompletionSource<Cmd<int>>();
            var scheduled = new ConcurrentQueue<Action>();
            var reported = new List<Exception>();
            var store = new Store<int, int, string>(
                update: (_, _) => Then((_, _) => completion.Task),
                initialState: 0,
                scheduleAsyncCompletion: scheduled.Enqueue,
                reportUnhandledException: reported.Add
            );

            DispatchWithoutSynchronizationContext(store, 1);
            store.Dispose();
            Task.Run(() => completion.TrySetException(new ApplicationException())).GetAwaiter().GetResult();

            Assert.That(store.IsFaulted, Is.False);
            Assert.That(scheduled, Is.Empty);
            Assert.That(reported, Is.Empty);
        }

        [Test]
        public void AsyncCompletion_WithScheduler_AppliesFollowUpWhenOwnerRunsCallback()
        {
            var completionSource = new OperationCompletionSource<Cmd<int, string>>();
            var operation = Cmd.Defer<int, string>((_, _) => completionSource.Task);
            var followUp = Cmd.Apply<int>(static state => TransitionResult<int>.Commit(state + 10));
            var scheduled = new ConcurrentQueue<Action>();
            using var store = new Store<int, int, string>(
                update: (state, intent, _) => Commit(state + intent, then: operation),
                initialState: 0,
                scheduleAsyncCompletion: scheduled.Enqueue
            );

            DispatchWithoutSynchronizationContext(store, 1);

            Task.Run(() => completionSource.TrySetResult(followUp)).GetAwaiter().GetResult();

            var stateBeforeCallback = store.CurrentState;

            Assert.That(scheduled.TryDequeue(out var callback), Is.True);

            callback!();

            Assert.That(stateBeforeCallback, Is.EqualTo(1));
            Assert.That(store.CurrentState, Is.EqualTo(11));
        }

        [Test]
        public void AsyncFailure_WithScheduler_ReportsOriginalFailureWhenOwnerRunsCallback()
        {
            var completionSource = new OperationCompletionSource<Cmd<int>>();
            var operation = Cmd.Defer<int>((_, _) => completionSource.Task);
            var failure = new ApplicationException("Scheduled operation failed.");
            var scheduled = new ConcurrentQueue<Action>();
            var reported = new List<Exception>();
            using var store = new Store<int, int, string>(
                update: (state, _, _) => Commit(state, then: operation),
                initialState: 0,
                scheduleAsyncCompletion: scheduled.Enqueue,
                reportUnhandledException: reported.Add
            );

            DispatchWithoutSynchronizationContext(store, 1);

            Task.Run(() => completionSource.TrySetException(failure)).GetAwaiter().GetResult();

            Assert.That(store.IsFaulted, Is.True);
            Assert.That(reported, Is.Empty);
            Assert.Throws<InvalidOperationException>(() => store.Dispatch(2));
            Assert.That(scheduled.TryDequeue(out var callback), Is.True);

            callback!();

            Assert.That(reported, Is.EqualTo(new[] { failure }));
            Assert.That(store.CanDispose, Is.True);
        }

        [Test]
        public void AsyncFailure_WhenSchedulerThrowsBeforeCallback_ReportsBothFailuresAndIgnoresLateCallback()
        {
            var completionSource = new OperationCompletionSource<Cmd<int>>();
            var operation = Cmd.Defer<int>((_, _) => completionSource.Task);
            var operationFailure = new ApplicationException("Operation failed.");
            var schedulingFailure = new InvalidOperationException("Could not schedule completion.");
            var scheduled = new ConcurrentQueue<Action>();
            var reported = new List<Exception>();
            using var store = new Store<int, int, string>(
                update: (state, intent) => intent == 1 ? Then(operation) : Commit(state + intent),
                initialState: 0,
                scheduleAsyncCompletion: callback =>
                {
                    scheduled.Enqueue(callback);

                    throw schedulingFailure;
                },
                reportUnhandledException: reported.Add
            );

            DispatchWithoutSynchronizationContext(store, 1);

            Task.Run(() => completionSource.TrySetException(operationFailure)).GetAwaiter().GetResult();

            Assert.That(reported, Has.Count.EqualTo(1));
            Assert.That(reported[0], Is.TypeOf<AggregateException>());

            var combinedFailure = (AggregateException)reported[0];

            Assert.That(
                combinedFailure.InnerExceptions,
                Is.EqualTo(new Exception[] { operationFailure, schedulingFailure })
            );

            Assert.That(scheduled.TryDequeue(out var callback), Is.True);

            callback!();

            Assert.That(store.IsFaulted, Is.True);
            Assert.Throws<InvalidOperationException>(() => store.Dispatch(2));
            Assert.That(reported, Has.Count.EqualTo(1));
            Assert.That(store.CurrentState, Is.Zero);
        }

        [Test]
        public void AsyncFailure_WhenSchedulerThrowsAfterCallback_ReportsEachFailureOnce()
        {
            var completionSource = new OperationCompletionSource<Cmd<int>>();
            var operation = Cmd.Defer<int>((_, _) => completionSource.Task);
            var operationFailure = new ApplicationException("Operation failed.");
            var schedulingFailure = new InvalidOperationException("Scheduler failed after invoking completion.");
            using var scheduler = new ThrowAfterCompletionScheduler(schedulingFailure);
            var reported = new List<Exception>();
            using var store = new Store<int, int, string>(
                update: (_, _) => Then(operation),
                initialState: 0,
                scheduleAsyncCompletion: scheduler.Post,
                reportUnhandledException: reported.Add
            );

            DispatchWithoutSynchronizationContext(store, 1);

            var worker = Task.Run(() => completionSource.TrySetException(operationFailure));
            scheduler.RunOnOwner();
            worker.GetAwaiter().GetResult();

            Assert.That(reported, Is.EqualTo(new Exception[] { operationFailure, schedulingFailure }));
            Assert.That(store.IsFaulted, Is.True);
            Assert.Throws<InvalidOperationException>(() => store.Dispatch(2));
        }

        [Test]
        public void AsyncSuccess_WhenSchedulerThrows_ReportsSchedulingFailureAndIgnoresLateCallback()
        {
            var completionSource = new OperationCompletionSource<Cmd<int>>();
            var operation = Cmd.Defer<int>((_, _) => completionSource.Task);
            var followUp = Cmd.Apply<int>(static state => TransitionResult<int>.Commit(state + 10));
            var schedulingFailure = new InvalidOperationException("Could not schedule completion.");
            var scheduled = new ConcurrentQueue<Action>();
            var reported = new List<Exception>();
            using var store = new Store<int, int, string>(
                update: (state, intent) => Commit(state + intent, then: operation),
                initialState: 0,
                scheduleAsyncCompletion: callback =>
                {
                    scheduled.Enqueue(callback);

                    throw schedulingFailure;
                },
                reportUnhandledException: reported.Add
            );

            DispatchWithoutSynchronizationContext(store, 1);

            Task.Run(() => completionSource.TrySetResult(followUp)).GetAwaiter().GetResult();

            Assert.That(scheduled.TryDequeue(out var callback), Is.True);

            callback!();

            Assert.That(reported, Is.EqualTo(new[] { schedulingFailure }));
            Assert.That(store.CurrentState, Is.EqualTo(1));
            Assert.That(store.IsFaulted, Is.True);
        }

        [Test]
        public void AsyncSuccess_WhenSchedulerThrowsAfterCallback_KeepsSuccessfulTransition()
        {
            var completion = new OperationCompletionSource<Cmd<int>>();
            var failure = new ApplicationException("Scheduler failed after completion.");
            using var scheduler = new ThrowAfterCompletionScheduler(failure);
            var followUp = Cmd.Apply<int>(state => TransitionResult<int>.Commit(state + 10));
            var reported = new List<Exception>();
            using var store = new Store<int, int, string>(
                update: (state, intent) => intent == 1 ? Then((_, _) => completion.Task) : Commit(state + intent),
                initialState: 0,
                scheduleAsyncCompletion: scheduler.Post,
                reportUnhandledException: reported.Add
            );

            DispatchWithoutSynchronizationContext(store, 1);

            var worker = Task.Run(() => completion.TrySetResult(followUp));
            scheduler.RunOnOwner();
            worker.GetAwaiter().GetResult();
            store.Dispatch(2);

            Assert.That(reported, Is.EqualTo(new[] { failure }));
            Assert.That(store.IsFaulted, Is.False);
            Assert.That(store.CurrentState, Is.EqualTo(12));
        }

        [Test]
        public void AsyncFailure_OnOwner_BypassesSchedulerAndReportsOnce()
        {
            var completion = new OperationCompletionSource<Cmd<int>>();
            var failure = new ApplicationException("Owner operation failed.");
            var scheduled = new Queue<Action>();
            using var store = new Store<int, int>(
                update: (_, _) => TransitionResult<int>.Then((_, _) => completion.Task),
                initialState: 0,
                scheduleAsyncCompletion: scheduled.Enqueue
            );

            store.Dispatch(1);
            var reported = CaptureGlobalReports(() => completion.TrySetException(failure));

            Assert.That(store.IsFaulted, Is.True);
            Assert.That(scheduled, Is.Empty);
            Assert.That(reported, Is.EqualTo(new[] { failure }));
        }

        [Test]
        public void AsyncFailure_WithoutHandlers_RethrowsOriginalFromScheduledCallbackOnce()
        {
            var completion = new OperationCompletionSource<Cmd<int>>();
            var failure = new ApplicationException("Worker operation failed.");
            var scheduled = new ConcurrentQueue<Action>();
            using var store = new Store<int, int>(
                update: (_, _) => TransitionResult<int>.Then((_, _) => completion.Task),
                initialState: 0,
                scheduleAsyncCompletion: scheduled.Enqueue
            );

            Assert.That(Store.UnhandledExceptionHandler, Is.Null);
            DispatchWithoutSynchronizationContext(store, 1);
            Task.Run(() => completion.TrySetException(failure)).GetAwaiter().GetResult();

            Assert.That(store.IsFaulted, Is.True);
            Assert.That(scheduled.TryDequeue(out var callback), Is.True);

            var thrown = Assert.Throws<ApplicationException>(() => callback!());

            Assert.That(thrown, Is.SameAs(failure));
            Assert.DoesNotThrow(() => callback!());
        }

        [Test]
        public void AsyncFailure_WhenLocalHandlerFailsWithoutGlobalHandler_ThrowsBothFailures()
        {
            var completion = new OperationCompletionSource<Cmd<int>>();
            var failure = new ApplicationException("Operation failed.");
            var handlerFailure = new InvalidOperationException("Local handler failed.");
            var scheduled = new ConcurrentQueue<Action>();
            using var store = new Store<int, int>(
                update: (_, _) => TransitionResult<int>.Then((_, _) => completion.Task),
                initialState: 0,
                scheduleAsyncCompletion: scheduled.Enqueue,
                reportUnhandledException: _ => throw handlerFailure
            );

            DispatchWithoutSynchronizationContext(store, 1);
            Task.Run(() => completion.TrySetException(failure)).GetAwaiter().GetResult();

            Assert.That(scheduled.TryDequeue(out var callback), Is.True);

            var thrown = Assert.Throws<AggregateException>(() => callback!());

            Assert.That(thrown!.InnerExceptions, Is.EqualTo(new Exception[] { failure, handlerFailure }));
        }

        [Test]
        public void AsyncFollowUp_WhenScheduledTransitionThrowsCancellation_ReportsWrappedFailure()
        {
            var completion = new OperationCompletionSource<Cmd<int>>();
            var failure = new OperationCanceledException();
            var followUp = Cmd.Apply<int>(_ => throw failure);
            var scheduled = new ConcurrentQueue<Action>();
            var reported = new List<Exception>();
            using var store = new Store<int, int>(
                update: (_, _) => TransitionResult<int>.Then((_, _) => completion.Task),
                initialState: 0,
                scheduleAsyncCompletion: scheduled.Enqueue,
                reportUnhandledException: reported.Add
            );

            DispatchWithoutSynchronizationContext(store, 1);
            Task.Run(() => completion.TrySetResult(followUp)).GetAwaiter().GetResult();

            Assert.That(scheduled.TryDequeue(out var callback), Is.True);

            callback!();

            Assert.That(store.IsFaulted, Is.True);
            Assert.That(reported, Has.Count.EqualTo(1));
            Assert.That(reported[0], Is.TypeOf<InvalidOperationException>());
            Assert.That(reported[0].InnerException, Is.SameAs(failure));
        }

        // 소유 스레드가 콜백을 먼저 실행하고 워커가 그 뒤에 예약 예외를 던지는 순서를 재현한다.
        private sealed class ThrowAfterCompletionScheduler : IDisposable
        {
            private readonly Exception _failure;
            private readonly BlockingCollection<Action> _callbacks = new();
            private readonly ManualResetEventSlim _completed = new();

            public ThrowAfterCompletionScheduler(Exception failure)
            {
                _failure = failure;
            }

            public void Post(Action callback)
            {
                _callbacks.Add(callback);

                if (!_completed.Wait(TimeSpan.FromSeconds(5)))
                {
                    throw new TimeoutException("The owner thread did not run the callback.");
                }

                throw _failure;
            }

            public void RunOnOwner()
            {
                try
                {
                    Assert.That(_callbacks.TryTake(out var callback, TimeSpan.FromSeconds(5)), Is.True);
                    callback!();
                }
                finally
                {
                    _completed.Set();
                }
            }

            public void Dispose()
            {
                _completed.Dispose();
                _callbacks.Dispose();
            }
        }
    }
}
