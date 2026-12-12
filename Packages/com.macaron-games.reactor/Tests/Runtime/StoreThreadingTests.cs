// ReSharper disable AccessToDisposedClosure

#nullable enable

using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine.TestTools;

using static Macaron.Reactor.TransitionResult<int, string>;

namespace Macaron.Reactor.Tests
{
    public sealed class StoreThreadingTests
    {
        private static void DispatchWithoutSynchronizationContext(Store<int, int, string> store, int intent)
        {
            // 워커에서 완료 처리가 시작되도록 ValueTask가 Unity 컨텍스트를 캡처하지 않게 한다.
            var context = SynchronizationContext.Current;

            try
            {
                SynchronizationContext.SetSynchronizationContext(null);
                store.Dispatch(intent);
            }
            finally
            {
                SynchronizationContext.SetSynchronizationContext(context);
            }
        }

        [Test]
        public void Dispatch_FromAnotherThread_ThrowsBeforeUpdatingState()
        {
            using var store = new Store<int, int, string>(
                update: static (state, intent, _) => Commit(state + intent),
                initialState: 0
            );

            var dispatch = Task.Run(() => store.Dispatch(1));
            var failure = Assert.Throws<InvalidOperationException>(() => dispatch.GetAwaiter().GetResult());

            Assert.That(failure.Message, Does.StartWith("Dispatch must run on the thread that created the store"));
            Assert.That(store.CurrentState, Is.Zero);
        }

        [Test]
        public void Dispose_FromAnotherThread_ThrowsAndLeavesStoreUsable()
        {
            using var store = new Store<int, int, string>(
                update: static (state, intent, _) => Commit(state + intent),
                initialState: 0
            );

            var disposal = Task.Run(store.Dispose);
            var failure = Assert.Throws<InvalidOperationException>(() => disposal.GetAwaiter().GetResult());

            store.Dispatch(1);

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

#if !REACTOR_UNITASK && !REACTOR_AWAITABLE
        [UnityTest]
        public IEnumerator ValueTask_WhenWorkerCompletesTask_ResumesOnCapturedUnityContext()
        {
            var completion = new TaskCompletionSource<Cmd<int>>();
            var operation = Cmd.Defer<int>((_, _) => new ValueTask<Cmd<int>>(completion.Task));
            var followUp = Cmd.Apply<int>(static state => TransitionResult<int>.Commit(state + 10));
            var ownerThread = Environment.CurrentManagedThreadId;
            var commitThreads = new List<int>();
            using var store = new Store<int, int>(
                update: (state, intent) => TransitionResult<int>.Commit(state + intent, then: operation),
                initialState: 0
            );
            store.StateCommitted += _ => commitThreads.Add(Environment.CurrentManagedThreadId);

            store.Dispatch(1);
            Task.Run(() => completion.SetResult(followUp)).GetAwaiter().GetResult();

            Assert.That(store.CurrentState, Is.EqualTo(1));

            yield return null;
            yield return null;

            Assert.That(store.CurrentState, Is.EqualTo(11));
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
        }

        [Test]
        public void AsyncFailure_FromAnotherThread_ReportsViolationAndLeavesStoreUsable()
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

            store.Dispatch(2);

            Assert.That(reported, Has.Count.EqualTo(1));
            Assert.That(reported[0], Is.TypeOf<InvalidOperationException>());
            Assert.That(reported[0].InnerException, Is.SameAs(failure));
            Assert.That(store.CurrentState, Is.EqualTo(3));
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

            callback();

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

            Assert.That(scheduled.TryDequeue(out var callback), Is.True);

            callback!();

            Assert.That(reported, Is.EqualTo(new[] { failure }));
            Assert.Throws<ObjectDisposedException>(() => store.Dispatch(2));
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

            store.Dispatch(2);

            Assert.That(reported, Has.Count.EqualTo(1));
            Assert.That(store.CurrentState, Is.EqualTo(2));
        }

        [Test]
        public void AsyncFailure_WhenSchedulerThrowsAfterCallback_ReportsEachFailureOnce()
        {
            var completionSource = new OperationCompletionSource<Cmd<int>>();
            var operation = Cmd.Defer<int>((_, _) => completionSource.Task);
            var operationFailure = new ApplicationException("Operation failed.");
            var schedulingFailure = new InvalidOperationException("Scheduler failed after invoking completion.");
            var reported = new List<Exception>();
            using var store = new Store<int, int, string>(
                update: (_, _) => Then(operation),
                initialState: 0,
                scheduleAsyncCompletion: callback =>
                {
                    callback();

                    throw schedulingFailure;
                },
                reportUnhandledException: reported.Add
            );

            store.Dispatch(1);

            completionSource.TrySetException(operationFailure);

            Assert.That(reported, Is.EqualTo(new Exception[] { operationFailure, schedulingFailure }));
            Assert.Throws<ObjectDisposedException>(() => store.Dispatch(2));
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

            store.Dispatch(1);

            completionSource.TrySetResult(followUp);

            Assert.That(scheduled.TryDequeue(out var callback), Is.True);

            callback!();

            Assert.That(reported, Is.EqualTo(new[] { schedulingFailure }));
            Assert.That(store.CurrentState, Is.EqualTo(1));
        }
    }
}
