// ReSharper disable AccessToDisposedClosure
// ReSharper disable DisposeOnUsingVariable

#nullable enable

using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using System.Threading;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

using static Macaron.Reactor.TransitionResult<int, string>;

namespace Macaron.Reactor.Tests
{
    public sealed class StoreTests
    {
        private static List<Exception> CaptureGlobalReports(Action action)
        {
            var reported = new List<Exception>();
            var previousHandler = Store.UnhandledExceptionHandler;

            Store.UnhandledExceptionHandler = reported.Add;

            try
            {
                action();
            }
            finally
            {
                Store.UnhandledExceptionHandler = previousHandler;
            }

            return reported;
        }

        [Test]
        public void SchedulingFailure_WhenLocalHandlerThrows_ReportsBothFailuresAndLeavesStoreUsable()
        {
            var completion = new OperationCompletionSource<Cmd<int>>();
            var schedulingFailure = new InvalidOperationException("Scheduling failed.");
            var handlerFailure = new ApplicationException("Store exception handler failed.");
            using var store = new Store<int, int>(
                update: (state, intent) => intent == 1
                    ? TransitionResult<int>.Then((_, _) => completion.Task)
                    : TransitionResult<int>.Commit(state + intent),
                initialState: 0,
                scheduleAsyncCompletion: _ => throw schedulingFailure,
                reportUnhandledException: _ => throw handlerFailure
            );

            store.Dispatch(1);

            var reported = CaptureGlobalReports(() => completion.TrySetResult(Cmd<int>.None));

            store.Dispatch(2);

            Assert.That(reported, Has.Count.EqualTo(1));
            Assert.That(reported[0], Is.TypeOf<AggregateException>());

            var combinedFailure = (AggregateException)reported[0];

            Assert.That(
                combinedFailure.InnerExceptions,
                Is.EqualTo(new Exception[] { schedulingFailure, handlerFailure })
            );
            Assert.That(store.CurrentState, Is.EqualTo(2));
        }

        [TestCase(false, TestName = "Dispatch_WithoutEffectsParameter_CommitsEachUpdateInOrder")]
        [TestCase(true, TestName = "Dispatch_WithEffectsParameter_CommitsEachUpdateInOrder")]
        public void Dispatch_WithoutFollowUp_CommitsEachUpdateInOrder(bool withEffectsParameter)
        {
            const int initialState = 3;
            Func<int, int, TransitionResult<int, string>> update = static (state, intent) =>
            {
                return Commit(state * 10 + intent);
            };
            using var store = withEffectsParameter
                ? new Store<int, int, string>((state, intent, _) => update(state, intent), initialState)
                : new Store<int, int, string>(update, initialState);
            var states = new List<int>();
            var stateBeforeDispatch = store.CurrentState;

            store.StateCommitted += states.Add;

            store.Dispatch(2);
            store.Dispatch(5);

            Assert.That(stateBeforeDispatch, Is.EqualTo(initialState));
            Assert.That(store.CurrentState, Is.EqualTo(325));
            Assert.That(states, Is.EqualTo(new[] { 32, 325 }));
        }

        [Test]
        public void Dispatch_WhenUpdateEmitsAnEffect_PublishesItOncePerDispatch()
        {
            using var store = new Store<int, int, int>(
                update: static (_, intent, effects) =>
                {
                    effects.Enqueue(intent);

                    return TransitionResult<int, int>.Commit(intent);
                },
                initialState: 0
            );
            var effects = new List<int>();

            store.EffectEmitted += effects.Add;

            store.Dispatch(2);
            store.Dispatch(3);

            Assert.That(effects, Is.EqualTo(new[] { 2, 3 }));
        }

        [Test]
        public void Dispatch_WhenFollowUpReturnsNone_EmitsEffectsInOrderWithoutCommitting()
        {
            using var store = new Store<int, int, string>(
                update: static (_, _, effects) =>
                {
                    effects.Enqueue("update");

                    return Then(static (state, pending) =>
                    {
                        pending.Enqueue($"saved {state}");
                        return None;
                    });
                },
                initialState: 7
            );
            var committedStates = new List<int>();
            var emittedEffects = new List<string>();

            store.StateCommitted += committedStates.Add;
            store.EffectEmitted += emittedEffects.Add;

            store.Dispatch(1);

            Assert.That(committedStates, Is.Empty);
            Assert.That(emittedEffects, Is.EqualTo(new[] { "update", "saved 7" }));
        }

        [Test]
        public void Dispatch_WhenTwoParameterThenLambdaReturnsCommit_AppliesTransitionResult()
        {
            using var store = new Store<int, int, string>(
                update: static (_, _) => Then(static (state, _) => Commit(state + 1)),
                initialState: 7
            );

            store.Dispatch(1);

            Assert.That(store.CurrentState, Is.EqualTo(8));
        }

        [Test]
        public void Dispatch_WhenThenOperationReturnsEffectlessCommand_RunsItAfterCompletion()
        {
            var completion = new OperationCompletionSource<Cmd<int>>();
            using var store = new Store<int, int, string>(
                update: (_, _) => Then((_, _) => completion.Task),
                initialState: 7
            );
            var committedStates = new List<int>();

            store.StateCommitted += committedStates.Add;

            store.Dispatch(1);

            Assert.That(committedStates, Is.Empty);

            completion.TrySetResult(Cmd.Apply<int>(static state => TransitionResult<int>.Commit(state + 1)));

            Assert.That(committedStates, Is.EqualTo(new[] { 8 }));
        }

        [Test]
        public void Dispatch_WhenUpdateAndFollowUpEnqueueEffects_PublishesEachInOrderAfterCommit()
        {
            Transition<int, string> reportTotal = static (state, effects) =>
            {
                effects.Enqueue($"total {state}");
                return None;
            };
            Cmd<int, string> followUp = reportTotal;
            Update<int, int, string> update = (state, amount, effects) =>
            {
                for (var i = 1; i <= amount; i++)
                {
                    effects.Enqueue($"item {state + i}");
                }

                return Commit(state + amount, then: followUp);
            };
            using var store = new Store<int, int, string>(update, initialState: 0);
            var notifications = new List<string>();

            store.StateCommitted += state => notifications.Add($"state {state}");
            store.EffectEmitted += notifications.Add;

            store.Dispatch(2);
            store.Dispatch(1);

            Assert.That(
                notifications,
                Is.EqualTo(new[]
                {
                    "state 2", "item 1", "item 2", "total 2",
                    "state 3", "item 3", "total 3"
                })
            );
        }

        [Test]
        public void Dispatch_WhenEffectHandlersChangeDuringNotification_AppliesChangesToNextEffect()
        {
            using var store = new Store<int, int, int>(
                update: static (_, _, effects) =>
                {
                    effects.Enqueue(1);
                    effects.Enqueue(2);

                    return TransitionResult<int, int>.None;
                },
                initialState: 0
            );
            var replacingHandlerEffects = new List<int>();
            var removedHandlerEffects = new List<int>();
            var addedHandlerEffects = new List<int>();

            store.EffectEmitted += ReplaceSubscriptions;
            store.EffectEmitted += removedHandlerEffects.Add;

            store.Dispatch(0);

            Assert.That(replacingHandlerEffects, Is.EqualTo(new[] { 1 }));
            Assert.That(removedHandlerEffects, Is.EqualTo(new[] { 1 }));
            Assert.That(addedHandlerEffects, Is.EqualTo(new[] { 2 }));

            #region Local Functions
            void ReplaceSubscriptions(int effect)
            {
                replacingHandlerEffects.Add(effect);

                store.EffectEmitted -= ReplaceSubscriptions;
                store.EffectEmitted -= removedHandlerEffects.Add;
                store.EffectEmitted += addedHandlerEffects.Add;
            }
            #endregion
        }

        [Test]
        public void Dispatch_WhenUpdateReturnsNone_KeepsStateWithoutCommitting()
        {
            const string initialState = "initial";
            using var store = new Store<string, int, string>(
                update: static (_, _) => TransitionResult<string, string>.None,
                initialState: initialState
            );
            var states = new List<string>();

            store.StateCommitted += states.Add;

            store.Dispatch(1);

            Assert.That(store.CurrentState, Is.EqualTo(initialState));
            Assert.That(states, Is.Empty);
        }

        [TestCase(0)]
        [TestCase(7)]
        public void Dispatch_WhenUpdateReturnsExplicitState_CommitsIt(int nextState)
        {
            using var store = new Store<int, int, string>(
                update: static (_, intent, _) => Commit(intent),
                initialState: 7
            );
            var states = new List<int>();

            store.StateCommitted += states.Add;

            store.Dispatch(nextState);

            Assert.That(store.CurrentState, Is.EqualTo(nextState));
            Assert.That(states, Is.EqualTo(new[] { nextState }));
        }

        [Test]
        public void Dispatch_WhenUpdateHasNoEffectsParameter_EmitsEffectFromFollowUpCommand()
        {
            var followUp = Cmd.Apply<int, string>(static (state, effects) =>
            {
                effects.Enqueue($"loaded {state}");

                return Commit(state + 1);
            });
            using var store = new Store<int, string, string>(
                update: (state, intent) => Commit(state + intent.Length, then: followUp),
                initialState: 10
            );
            var effects = new List<string>();

            store.EffectEmitted += effects.Add;

            store.Dispatch("load");

            Assert.That(store.CurrentState, Is.EqualTo(15));
            Assert.That(effects, Is.EqualTo(new[] { "loaded 14" }));
        }

        [Test]
        public void Dispatch_WithSyncFollowUp_CommitsBothStateChanges()
        {
            var followUp = Cmd.Apply<int>(static state => TransitionResult<int>.Commit(state * 2));
            using var store = new Store<int, int, string>(
                update: (state, intent, _) => Commit(state + intent, then: followUp),
                initialState: 3
            );
            var states = new List<int>();

            store.StateCommitted += states.Add;

            store.Dispatch(2);

            Assert.That(store.CurrentState, Is.EqualTo(10));
            Assert.That(states, Is.EqualTo(new[] { 5, 10 }));
        }

        [TestCase(false, TestName = "Dispatch_WhenStateOnlyFollowUpReturnsNone_SkipsFollowUpCommit")]
        [TestCase(true, TestName = "Dispatch_WhenEffectfulFollowUpReturnsNone_SkipsFollowUpCommit")]
        public void Dispatch_WhenFollowUpReturnsNone_SkipsFollowUpCommit(bool withEffectType)
        {
            var followUp = withEffectType
                ? Cmd.Apply<int, string>(static (_, _) => None)
                : Cmd.Apply<int>(static _ => TransitionResult<int>.None);
            using var store = new Store<int, int, string>(
                update: (state, intent, _) => Commit(state + intent, then: followUp),
                initialState: 3
            );
            var states = new List<int>();

            store.StateCommitted += states.Add;

            store.Dispatch(2);

            Assert.That(store.CurrentState, Is.EqualTo(5));
            Assert.That(states, Is.EqualTo(new[] { 5 }));
        }

        [Test]
        public void Dispatch_WhenEffectfulFollowUpReturnsNone_PublishesItsEffect()
        {
            var followUp = Cmd.Apply<int, string>(static (_, effects) =>
            {
                effects.Enqueue("follow-up");

                return None;
            });
            using var store = new Store<int, int, string>(
                update: (state, intent, _) => Commit(state + intent, then: followUp),
                initialState: 3
            );
            var effects = new List<string>();

            store.EffectEmitted += effects.Add;

            store.Dispatch(2);

            Assert.That(effects, Is.EqualTo(new[] { "follow-up" }));
        }

        [Test]
        public void Dispatch_WhenCommitHasEffectOnlyFollowUp_PublishesEffectWithStateAtExecution()
        {
            const int intentWithFollowUp = 2;
            using var store = new Store<int, int, string>(
                update: static (state, intent) =>
                {
                    var nextState = state + intent;
                    if (intent == intentWithFollowUp)
                    {
                        return Commit(nextState, then: static (current, effects) =>
                        {
                            effects.Enqueue($"effect {current}");
                            return None;
                        });
                    }

                    return Commit(nextState);
                },
                initialState: 3
            );
            var notifications = new List<string>();

            store.StateCommitted += state =>
            {
                notifications.Add($"state {state}");
                if (state == 5)
                {
                    store.Dispatch(3);
                }
            };
            store.EffectEmitted += notifications.Add;

            store.Dispatch(intentWithFollowUp);

            Assert.That(notifications, Is.EqualTo(new[] { "state 5", "state 8", "effect 8" }));
        }

        [Test]
        public void PendingOperation_WhenCompletingWithNone_DoesNotPublishAnotherNotification()
        {
            var completionSource = new OperationCompletionSource<Cmd<int, string>>();
            var operation = Cmd.Defer<int, string>((_, _) => completionSource.Task);
            using var store = new Store<int, int, string>(
                update: (state, intent, effects) =>
                {
                    effects.Enqueue("updated");

                    return Commit(state + intent, then: operation);
                },
                initialState: 3
            );
            var states = new List<int>();
            var effects = new List<string>();

            store.StateCommitted += states.Add;
            store.EffectEmitted += effects.Add;

            store.Dispatch(4);

            var completed = completionSource.TrySetResult(Cmd<int, string>.None);

            Assert.That(completed, Is.True);
            Assert.That(store.CurrentState, Is.EqualTo(7));
            Assert.That(states, Is.EqualTo(new[] { 7 }));
            Assert.That(effects, Is.EqualTo(new[] { "updated" }));
        }

        [Test]
        public void Dispatch_WhenPendingOperationReturnsFollowUp_AppliesIt()
        {
            var completionSource = new OperationCompletionSource<Cmd<int>>();
            var operation = Cmd.Defer<int>((_, _) => completionSource.Task);
            var followUp = Cmd.Apply<int>(static state => TransitionResult<int>.Commit(state + 10));
            using var store = new Store<int, int, string>(
                update: (state, intent, _) => Commit(state + intent, then: operation),
                initialState: 0
            );

            store.Dispatch(1);

            var completed = completionSource.TrySetResult(followUp);

            Assert.That(completed, Is.True);
            Assert.That(store.CurrentState, Is.EqualTo(11));
        }

        [Test]
        public void PendingOperation_WhenCompletingWithEffectOnlyTransition_EmitsEffectWithStateAtExecution()
        {
            const int intentWithOperation = 1;
            var completionSource = new OperationCompletionSource<Cmd<int, string>>();
            var operation = Cmd.Defer<int, string>((_, _) => completionSource.Task);
            var followUp = Cmd.Apply<int, string>(static (state, effects) =>
            {
                effects.Enqueue($"saved {state}");
                return None;
            });
            using var store = new Store<int, int, string>(
                update: (state, intent) =>
                {
                    var nextState = state + intent;
                    return intent == intentWithOperation
                        ? Commit(nextState, then: operation)
                        : Commit(nextState);
                },
                initialState: 0
            );
            var states = new List<int>();
            var effects = new List<string>();

            store.StateCommitted += states.Add;
            store.EffectEmitted += effects.Add;

            store.Dispatch(intentWithOperation);
            store.Dispatch(2);
            var completed = completionSource.TrySetResult(followUp);

            Assert.That(completed, Is.True);
            Assert.That(states, Is.EqualTo(new[] { 1, 3 }));
            Assert.That(effects, Is.EqualTo(new[] { "saved 3" }));
        }

        [Test]
        public void PendingOperation_WhenFollowUpFails_ReportsOriginalExceptionAndDisposesStore()
        {
            var completionSource = new OperationCompletionSource<Cmd<int>>();
            var operation = Cmd.Defer<int>((_, _) => completionSource.Task);
            var failure = new ApplicationException("Follow-up transition failed.");
            var followUp = Cmd.Apply<int>(_ => throw failure);
            using var store = new Store<int, int, string>(
                update: (state, _) => Commit(state, then: operation),
                initialState: 0
            );

            store.Dispatch(1);

            var reported = CaptureGlobalReports(() => completionSource.TrySetResult(followUp));

            Assert.That(reported, Is.EqualTo(new[] { failure }));
            Assert.Throws<ObjectDisposedException>(() => store.Dispatch(2));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void PendingOperation_WhenFollowUpThrowsCancellation_ReportsDispatchFailureAndDisposesStore(
            bool withScheduler
        )
        {
            var completionSource = new OperationCompletionSource<Cmd<int>>();
            var operation = Cmd.Defer<int>((_, _) => completionSource.Task);
            var cancellation = new OperationCanceledException("Follow-up transition failed.");
            var followUp = Cmd.Apply<int>(_ => throw cancellation);
            var scheduled = new Queue<Action>();
            using var store = new Store<int, int, string>(
                update: (state, _) => Commit(state, then: operation),
                initialState: 0,
                scheduleAsyncCompletion: withScheduler ? scheduled.Enqueue : null
            );

            store.Dispatch(1);

            var reported = CaptureGlobalReports(() =>
            {
                completionSource.TrySetResult(followUp);

                if (withScheduler)
                {
                    var resume = scheduled.Dequeue();

                    resume();
                }
            });

            Assert.That(reported, Has.Count.EqualTo(1));
            Assert.That(reported[0], Is.TypeOf<InvalidOperationException>());
            Assert.That(reported[0].InnerException, Is.SameAs(cancellation));
            Assert.Throws<ObjectDisposedException>(() => store.Dispatch(2));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Dispatch_WhenAsyncOperationIsAlreadySuccessful_AppliesFollowUpWithoutScheduling(bool withEffectType)
        {
            var followUp = Cmd.Apply<int>(static state => TransitionResult<int>.Commit(state + 10));
            var operation = withEffectType
                ? Cmd.Defer<int, string>((_, _) =>
                {
                    return OperationCompletionSource<Cmd<int, string>>.FromResult(followUp).Task;
                })
                : Cmd.Defer<int>((_, _) => OperationCompletionSource<Cmd<int>>.FromResult(followUp).Task);
            var scheduled = new Queue<Action>();
            using var store = new Store<int, int, string>(
                update: (state, intent) => Commit(state + intent, then: operation),
                initialState: 0,
                scheduleAsyncCompletion: scheduled.Enqueue
            );

            store.Dispatch(1);

            Assert.That(store.CurrentState, Is.EqualTo(11));
            Assert.That(scheduled, Is.Empty);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Dispatch_WhenAsyncOperationIsAlreadyFaulted_ThrowsWithoutScheduling(bool withEffectType)
        {
            var failure = new ApplicationException("Async operation failed.");
            var operation = withEffectType
                ? Cmd.Defer<int, string>((_, _) =>
                {
                    return OperationCompletionSource<Cmd<int, string>>.FromException(failure).Task;
                })
                : Cmd.Defer<int>((_, _) => OperationCompletionSource<Cmd<int>>.FromException(failure).Task);
            var scheduled = new Queue<Action>();
            using var store = new Store<int, int, string>(
                update: (state, _, _) => Commit(state, then: operation),
                initialState: 0,
                scheduleAsyncCompletion: scheduled.Enqueue
            );

            var thrown = Assert.Throws<ApplicationException>(() => store.Dispatch(1));

            Assert.That(thrown, Is.SameAs(failure));
            Assert.That(scheduled, Is.Empty);
            Assert.Throws<ObjectDisposedException>(() => store.Dispatch(2));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Dispatch_WhenAsyncOperationIsAlreadyCanceled_ThrowsAndDisposesStore(bool withEffectType)
        {
            var cancellationToken = new CancellationToken(canceled: true);
            var operation = withEffectType
                ? Cmd.Defer<int, string>((_, _) =>
                {
                    return OperationCompletionSource<Cmd<int, string>>.FromCanceled(cancellationToken).Task;
                })
                : Cmd.Defer<int>((_, _) => OperationCompletionSource<Cmd<int>>.FromCanceled(cancellationToken).Task);
            var scheduled = new Queue<Action>();
            using var store = new Store<int, int, string>(
                update: (state, intent) => Commit(state + intent, then: operation),
                initialState: 0,
                scheduleAsyncCompletion: scheduled.Enqueue
            );

            var thrown = Assert.Throws<InvalidOperationException>(() => store.Dispatch(1));

            Assert.That(thrown!.InnerException, Is.InstanceOf<OperationCanceledException>());
            var cancellation = (OperationCanceledException)thrown.InnerException!;
            Assert.That(cancellation.CancellationToken, Is.EqualTo(cancellationToken));
            Assert.That(scheduled, Is.Empty);
            Assert.That(store.CurrentState, Is.EqualTo(1));
            Assert.Throws<ObjectDisposedException>(() => store.Dispatch(2));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Dispatch_WhenOperationThrowsCancellationBeforeReturningTask_WrapsItAndDisposesStore(
            bool withEffectType
        )
        {
            var cancellation = new OperationCanceledException();
            var operation = withEffectType
                ? Cmd.Defer<int, string>((_, _) => throw cancellation)
                : Cmd.Defer<int>((_, _) => throw cancellation);
            using var store = new Store<int, int, string>(
                update: (state, intent) => Commit(state + intent, then: operation),
                initialState: 0
            );

            var thrown = Assert.Throws<InvalidOperationException>(() => store.Dispatch(1));

            Assert.That(thrown!.InnerException, Is.SameAs(cancellation));
            Assert.That(store.CurrentState, Is.EqualTo(1));
            Assert.Throws<ObjectDisposedException>(() => store.Dispatch(2));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void PendingOperation_WhenCanceledExternally_ReportsFailureAndDisposesStore(bool withEffectType)
        {
            var stateOnlyCompletion = new OperationCompletionSource<Cmd<int>>();
            var effectfulCompletion = new OperationCompletionSource<Cmd<int, string>>();
            var operation = withEffectType
                ? Cmd.Defer<int, string>((_, _) => effectfulCompletion.Task)
                : Cmd.Defer<int>((_, _) => stateOnlyCompletion.Task);
            using var store = new Store<int, int, string>(
                update: (state, intent) => Commit(state + intent, then: operation),
                initialState: 0
            );
            Func<CancellationToken, bool> cancel = withEffectType
                ? effectfulCompletion.TrySetCanceled
                : stateOnlyCompletion.TrySetCanceled;
            using var operationCancellation = new CancellationTokenSource();
            var cancellationToken = operationCancellation.Token;

            store.Dispatch(1);
            operationCancellation.Cancel();

            var reported = CaptureGlobalReports(() => cancel(cancellationToken));

            Assert.That(reported, Has.Count.EqualTo(1));
            Assert.That(reported[0], Is.TypeOf<InvalidOperationException>());
            Assert.That(reported[0].InnerException, Is.InstanceOf<OperationCanceledException>());
            var cancellation = (OperationCanceledException)reported[0].InnerException!;
            Assert.That(cancellation.CancellationToken, Is.EqualTo(cancellationToken));
            Assert.That(store.CurrentState, Is.EqualTo(1));
            Assert.Throws<ObjectDisposedException>(() => store.Dispatch(2));
        }

        [Test]
        public void PendingOperation_WhenCanceledWithScheduler_ReportsFailureOnScheduledCompletion()
        {
            var completion = new OperationCompletionSource<Cmd<int>>();
            var operation = Cmd.Defer<int>((_, _) => completion.Task);
            var scheduled = new Queue<Action>();
            using var store = new Store<int, int, string>(
                update: (state, intent) => intent == 1 ? Then(operation) : Commit(state + intent),
                initialState: 0,
                scheduleAsyncCompletion: scheduled.Enqueue
            );

            store.Dispatch(1);
            completion.TrySetCanceled();
            store.Dispatch(2);

            Assert.That(store.CurrentState, Is.EqualTo(2));
            Assert.That(scheduled, Has.Count.EqualTo(1));

            var reported = CaptureGlobalReports(scheduled.Dequeue());

            Assert.That(reported, Has.Count.EqualTo(1));
            Assert.That(reported[0], Is.TypeOf<InvalidOperationException>());
            Assert.That(reported[0].InnerException, Is.InstanceOf<OperationCanceledException>());
            Assert.Throws<ObjectDisposedException>(() => store.Dispatch(3));
        }

        [Test]
        public void PendingOperation_WhenCancellationIsHandled_AppliesFollowUpAndKeepsStoreUsable()
        {
            var completion = new OperationCompletionSource<int>();
            var operation = Cmd.Defer<int>(async (_, _) =>
            {
                try
                {
                    await completion.Task;
                    return Cmd<int>.None;
                }
                catch (OperationCanceledException)
                {
                    return Cmd.Apply<int>(static _ => TransitionResult<int>.Commit(0));
                }
            });
            using var store = new Store<int, int, string>(
                update: (state, intent) => intent == 1 ? Commit(1, then: operation) : Commit(state + intent),
                initialState: 0
            );
            var states = new List<int>();
            store.StateCommitted += states.Add;

            store.Dispatch(1);
            completion.TrySetCanceled();
            store.Dispatch(2);

            Assert.That(states, Is.EqualTo(new[] { 1, 0, 2 }));
        }

        [Test]
        public void Dispatch_WhenPendingOperationFaultsDuringNotification_StopsQueueAndDisposesStore()
        {
            var completionSource = new OperationCompletionSource<Cmd<int, string>>();
            var operation = Cmd.Defer<int, string>((_, _) => completionSource.Task);
            var queuedCommandRan = false;
            Cmd<int, string> queuedCommand = Cmd.Apply<int>(state =>
            {
                queuedCommandRan = true;

                return TransitionResult<int>.Commit(state);
            });
            using var store = new Store<int, int, string>(
                update: (_, intent, _) => intent == 1
                    ? Commit(intent, then: operation)
                    : Commit(intent, then: queuedCommand),
                initialState: 0
            );
            var failure = new ApplicationException("Pending operation failed.");

            store.Dispatch(1);

            store.StateCommitted += _ => completionSource.TrySetException(failure);

            var reported = CaptureGlobalReports(() => store.Dispatch(2));

            Assert.That(reported, Is.EqualTo(new[] { failure }));
            Assert.That(queuedCommandRan, Is.False);
            Assert.Throws<ObjectDisposedException>(() => store.Dispatch(3));
        }

        [Test]
        public void Dispatch_WhenTransitionAndCancellationCallbackFail_ThrowsTransitionException()
        {
            var transitionFailure = new InvalidOperationException("Transition failed.");
            var cancellationFailure = new ApplicationException("Cancellation callback failed.");
            CancellationToken storeCancellation = default;
            var operation = Cmd.Defer<int>((_, cancellationToken) =>
            {
                storeCancellation = cancellationToken;

                return OperationCompletionSource<Cmd<int>>.FromResult(Cmd<int>.None).Task;
            });
            using var store = new Store<int, int, string>(
                update: (state, intent, _) => intent == 1
                    ? Commit(state, then: operation)
                    : throw transitionFailure,
                initialState: 0
            );

            store.Dispatch(1);

            using var registration = storeCancellation.Register(() => throw cancellationFailure);

            LogAssert.Expect(LogType.Exception, new Regex(@"Cancellation callback failed\."));

            var thrown = Assert.Throws<InvalidOperationException>(() => store.Dispatch(2));

            Assert.That(thrown, Is.SameAs(transitionFailure));
            Assert.Throws<ObjectDisposedException>(() => store.Dispatch(3));
        }

        [Test]
        public void Dispatch_WithHandler_ReportsCleanupFailureAndThrowsTransitionException()
        {
            var transitionFailure = new InvalidOperationException("Transition failed.");
            var cancellationFailure = new ApplicationException("Cancellation callback failed.");
            var reportedFailures = new List<Exception>();
            CancellationToken storeCancellation = default;
            var operation = Cmd.Defer<int>((_, cancellationToken) =>
            {
                storeCancellation = cancellationToken;

                return OperationCompletionSource<Cmd<int>>.FromResult(Cmd<int>.None).Task;
            });
            using var store = new Store<int, int, string>(
                update: (state, intent, _) => intent == 1
                    ? Commit(state, then: operation)
                    : throw transitionFailure,
                initialState: 0,
                reportUnhandledException: reportedFailures.Add
            );

            store.Dispatch(1);

            using var registration = storeCancellation.Register(() => throw cancellationFailure);

            var thrown = Assert.Throws<InvalidOperationException>(() => store.Dispatch(2));

            Assert.That(thrown, Is.SameAs(transitionFailure));
            Assert.That(reportedFailures, Has.Count.EqualTo(1));
            Assert.That(reportedFailures[0], Is.TypeOf<AggregateException>());

            var cleanupFailure = (AggregateException)reportedFailures[0];

            Assert.That(cleanupFailure.InnerExceptions, Is.EqualTo(new[] { cancellationFailure }));
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void Dispatch_WhenCleanupReportingFails_PreservesTransitionExceptionAndReportsBothFailuresGlobally()
        {
            var transitionFailure = new InvalidOperationException("Transition failed.");
            var cancellationFailure = new ApplicationException("Cancellation callback failed.");
            var handlerFailure = new ApplicationException("Store exception handler failed.");
            Exception? reportedCleanup = null;
            var storeCancellation = CancellationToken.None;
            var operation = Cmd.Defer<int>((_, cancellationToken) =>
            {
                storeCancellation = cancellationToken;

                return OperationCompletionSource<Cmd<int>>.FromResult(Cmd<int>.None).Task;
            });
            using var store = new Store<int, int, string>(
                update: (state, intent) => intent == 1
                    ? Commit(state, then: operation)
                    : throw transitionFailure,
                initialState: 0,
                reportUnhandledException: exception =>
                {
                    reportedCleanup = exception;

                    throw handlerFailure;
                }
            );

            store.Dispatch(1);

            using var registration = storeCancellation.Register(() => throw cancellationFailure);

            var reported = CaptureGlobalReports(() =>
            {
                var thrown = Assert.Throws<InvalidOperationException>(() => store.Dispatch(2));

                Assert.That(thrown, Is.SameAs(transitionFailure));
            });

            Assert.That(reportedCleanup, Is.TypeOf<AggregateException>());

            var cleanupFailure = (AggregateException)reportedCleanup!;

            Assert.That(cleanupFailure.InnerExceptions, Is.EqualTo(new[] { cancellationFailure }));
            Assert.That(reported, Has.Count.EqualTo(1));
            Assert.That(reported[0], Is.TypeOf<AggregateException>());

            var combinedFailure = (AggregateException)reported[0];

            Assert.That(
                combinedFailure.InnerExceptions,
                Is.EqualTo(new Exception[] { cleanupFailure, handlerFailure })
            );
            Assert.Throws<ObjectDisposedException>(() => store.Dispatch(3));
        }

        [Test]
        public void PendingOperation_WhenOperationAndCancellationCallbackFail_ReportsBothToStoreHandler()
        {
            var operationFailure = new InvalidOperationException("Pending operation failed.");
            var cancellationFailure = new ApplicationException("Cancellation callback failed.");
            var completionSource = new OperationCompletionSource<Cmd<int, string>>();
            var storeCancellation = CancellationToken.None;
            var operation = Cmd.Defer<int, string>((_, cancellationToken) =>
            {
                storeCancellation = cancellationToken;

                return completionSource.Task;
            });
            var reported = new List<Exception>();
            using var store = new Store<int, int, string>(
                update: (state, _, _) => Commit(state, then: operation),
                initialState: 0,
                reportUnhandledException: reported.Add
            );

            store.Dispatch(1);

            using var registration = storeCancellation.Register(() => throw cancellationFailure);

            var globalReports = CaptureGlobalReports(() => completionSource.TrySetException(operationFailure));

            Assert.That(globalReports, Is.Empty);
            Assert.That(reported, Has.Count.EqualTo(2));
            Assert.That(reported[0], Is.TypeOf<AggregateException>());

            var cleanupFailure = (AggregateException)reported[0];

            Assert.That(cleanupFailure.InnerExceptions, Is.EqualTo(new[] { cancellationFailure }));
            Assert.That(reported[1], Is.SameAs(operationFailure));
            Assert.Throws<ObjectDisposedException>(() => store.Dispatch(2));
        }

        [Test]
        public void PendingOperation_WhenHandlerAlwaysThrows_ReportsEachFailureWithItsHandlerException()
        {
            var operationFailure = new InvalidOperationException("Pending operation failed.");
            var cancellationFailure = new ApplicationException("Cancellation callback failed.");
            var handlerFailure = new ApplicationException("Store exception handler failed.");
            var completionSource = new OperationCompletionSource<Cmd<int, string>>();
            var localReports = new List<Exception>();
            var storeCancellation = CancellationToken.None;
            var operation = Cmd.Defer<int, string>((_, cancellationToken) =>
            {
                storeCancellation = cancellationToken;

                return completionSource.Task;
            });
            using var store = new Store<int, int, string>(
                update: (state, _) => Commit(state, then: operation),
                initialState: 0,
                reportUnhandledException: exception =>
                {
                    localReports.Add(exception);

                    throw handlerFailure;
                }
            );

            store.Dispatch(1);

            using var registration = storeCancellation.Register(() => throw cancellationFailure);

            var reported = CaptureGlobalReports(() => completionSource.TrySetException(operationFailure));

            Assert.That(localReports, Has.Count.EqualTo(2));
            Assert.That(localReports[0], Is.TypeOf<AggregateException>());
            Assert.That(localReports[1], Is.SameAs(operationFailure));

            var cleanupFailure = (AggregateException)localReports[0];

            Assert.That(cleanupFailure.InnerExceptions, Is.EqualTo(new[] { cancellationFailure }));
            Assert.That(reported, Has.Count.EqualTo(2));
            Assert.That(reported, Has.All.TypeOf<AggregateException>());

            var cleanupReport = (AggregateException)reported[0];
            var operationReport = (AggregateException)reported[1];

            Assert.That(
                cleanupReport.InnerExceptions,
                Is.EqualTo(new Exception[] { cleanupFailure, handlerFailure })
            );
            Assert.That(
                operationReport.InnerExceptions,
                Is.EqualTo(new Exception[] { operationFailure, handlerFailure })
            );
            Assert.Throws<ObjectDisposedException>(() => store.Dispatch(2));
        }

        [Test]
        public void Dispatch_WhenHandlerThrowsDuringAsyncFailure_ReportsOperationBeforeDeferredCleanup()
        {
            var operationFailure = new InvalidOperationException("Pending operation failed.");
            var cancellationFailure = new ApplicationException("Cancellation callback failed.");
            var handlerFailure = new ApplicationException("Store exception handler failed.");
            var completionSource = new OperationCompletionSource<Cmd<int, string>>();
            var localReports = new List<Exception>();
            var storeCancellation = CancellationToken.None;
            var operation = Cmd.Defer<int, string>((_, cancellationToken) =>
            {
                storeCancellation = cancellationToken;

                return completionSource.Task;
            });
            using var store = new Store<int, int, string>(
                update: (_, intent) => Commit(
                    intent,
                    then: intent == 1 ? operation : Cmd<int, string>.None
                ),
                initialState: 0,
                reportUnhandledException: exception =>
                {
                    localReports.Add(exception);

                    throw handlerFailure;
                }
            );

            store.Dispatch(1);

            using var registration = storeCancellation.Register(() => throw cancellationFailure);

            store.StateCommitted += _ => completionSource.TrySetException(operationFailure);

            var reported = CaptureGlobalReports(() => store.Dispatch(2));

            Assert.That(localReports, Has.Count.EqualTo(2));
            Assert.That(localReports[0], Is.SameAs(operationFailure));
            Assert.That(localReports[1], Is.TypeOf<AggregateException>());

            var cleanupFailure = (AggregateException)localReports[1];

            Assert.That(cleanupFailure.InnerExceptions, Is.EqualTo(new[] { cancellationFailure }));
            Assert.That(reported, Has.Count.EqualTo(2));
            Assert.That(reported, Has.All.TypeOf<AggregateException>());

            var operationReport = (AggregateException)reported[0];
            var cleanupReport = (AggregateException)reported[1];

            Assert.That(
                operationReport.InnerExceptions,
                Is.EqualTo(new Exception[] { operationFailure, handlerFailure })
            );
            Assert.That(
                cleanupReport.InnerExceptions,
                Is.EqualTo(new Exception[] { cleanupFailure, handlerFailure })
            );
            Assert.Throws<ObjectDisposedException>(() => store.Dispatch(3));
        }

        [Test]
        public void Dispatch_AfterDispose_ThrowsBeforeCallingUpdate()
        {
            var updateCalled = false;
            using var store = new Store<int, int, string>(
                update: (state, _, _) =>
                {
                    updateCalled = true;

                    return Commit(state);
                },
                initialState: 0
            );

            store.Dispose();

            Assert.Throws<ObjectDisposedException>(() => store.Dispatch(1));
            Assert.That(updateCalled, Is.False);
        }

        [Test]
        public void Dispose_ReleasesEventSubscriberWhileStoreIsStillReachable()
        {
            using var store = new Store<int, int, int>(
                update: static (_, _) => TransitionResult<int, int>.None,
                initialState: 0
            );
            var subscriber = SubscribeWithList(store);

            store.Dispose();
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();

            var isSubscriberAlive = subscriber.TryGetTarget(out _);

            GC.KeepAlive(store);

            Assert.That(isSubscriberAlive, Is.False);

            #region Local Functions
            [MethodImpl(MethodImplOptions.NoInlining)]
            static WeakReference<List<int>> SubscribeWithList(Store<int, int, int> store)
            {
                var notifications = new List<int>();

                store.StateCommitted += notifications.Add;
                store.EffectEmitted += notifications.Add;

                return new WeakReference<List<int>>(notifications);
            }
            #endregion
        }

        [Test]
        public void Dispose_WhenCancellationCallbackFails_ThrowsAggregateException()
        {
            var cancellationFailure = new ApplicationException("Cancellation callback failed.");
            var reportedFailures = new List<Exception>();
            var storeCancellation = CancellationToken.None;
            var operation = Cmd.Defer<int>((_, cancellationToken) =>
            {
                storeCancellation = cancellationToken;

                return OperationCompletionSource<Cmd<int>>.FromResult(Cmd<int>.None).Task;
            });
            using var store = new Store<int, int, string>(
                update: (state, _, _) => Commit(state, then: operation),
                initialState: 0,
                reportUnhandledException: reportedFailures.Add
            );

            store.Dispatch(1);

            using var registration = storeCancellation.Register(() => throw cancellationFailure);

            var thrown = Assert.Throws<AggregateException>(store.Dispose);

            Assert.That(thrown!.InnerExceptions, Is.EqualTo(new[] { cancellationFailure }));
            Assert.That(reportedFailures, Is.Empty);
            Assert.Throws<ObjectDisposedException>(() => store.Dispatch(2));
        }

        [Test]
        public void Dispose_WhenOperationCancelsWithLinkedToken_SkipsCompletionAndErrorReporting()
        {
            var completion = new OperationCompletionSource<Cmd<int, string>>();
            var storeToken = CancellationToken.None;
            var operation = Cmd.Defer<int, string>((_, token) =>
            {
                storeToken = token;

                return completion.Task;
            });
            var scheduled = new Queue<Action>();
            using var store = new Store<int, int, string>(
                update: (_, _) => Then(operation),
                initialState: 0,
                scheduleAsyncCompletion: scheduled.Enqueue
            );

            store.Dispatch(1);

            using var linked = CancellationTokenSource.CreateLinkedTokenSource(storeToken);
            var linkedToken = linked.Token;
            var canceled = false;
            using var registration = linkedToken.Register(() => canceled = completion.TrySetCanceled(linkedToken));

            var reported = CaptureGlobalReports(store.Dispose);

            Assert.That(canceled, Is.True);
            Assert.That(scheduled, Is.Empty);
            Assert.That(reported, Is.Empty);
        }

        [Test]
        public void Dispose_WhenPendingOperationLaterCompletes_IgnoresFollowUp()
        {
            var completionSource = new OperationCompletionSource<Cmd<int>>();
            var operation = Cmd.Defer<int>((_, _) => completionSource.Task);
            var followUp = Cmd.Apply<int>(static state => TransitionResult<int>.Commit(state + 10));
            using var store = new Store<int, int, string>(
                update: (state, intent, _) => Commit(state + intent, then: operation),
                initialState: 0
            );

            store.Dispatch(1);
            store.Dispose();

            var completed = completionSource.TrySetResult(followUp);

            Assert.That(completed, Is.True);
            Assert.That(store.CurrentState, Is.EqualTo(1));
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void Dispose_WhenPendingOperationLaterFails_IgnoresFailure()
        {
            var completionSource = new OperationCompletionSource<Cmd<int, string>>();
            var operation = Cmd.Defer<int, string>((_, _) => completionSource.Task);
            var failure = new ApplicationException("Operation failed after disposal.");
            using var store = new Store<int, int, string>(
                update: (state, _) => Commit(state, then: operation),
                initialState: 0
            );

            store.Dispatch(1);
            store.Dispose();

            var completed = false;
            var reported = CaptureGlobalReports(() => completed = completionSource.TrySetException(failure));

            Assert.That(completed, Is.True);
            Assert.That(reported, Is.Empty);
        }

        [Test]
        public void Dispose_WhenPendingOperationCompletesInCancellationCallback_IgnoresFollowUp()
        {
            var completionSource = new OperationCompletionSource<Cmd<int, string>>();
            var storeCancellation = CancellationToken.None;
            var operation = Cmd.Defer<int, string>((_, cancellationToken) =>
            {
                storeCancellation = cancellationToken;

                return completionSource.Task;
            });
            var followUp = Cmd.Apply<int, string>(static (state, effects) =>
            {
                effects.Enqueue("late");

                return Commit(state + 10);
            });
            using var store = new Store<int, int, string>(
                update: (state, intent, _) => Commit(state + intent, then: operation),
                initialState: 0
            );
            var effects = new List<string>();

            store.EffectEmitted += effects.Add;

            store.Dispatch(1);

            var completed = false;
            using var registration = storeCancellation.Register(
                () => completed = completionSource.TrySetResult(followUp)
            );

            store.Dispose();

            Assert.That(completed, Is.True);
            Assert.That(store.CurrentState, Is.EqualTo(1));
            Assert.That(effects, Is.Empty);
            LogAssert.NoUnexpectedReceived();
        }
    }
}
