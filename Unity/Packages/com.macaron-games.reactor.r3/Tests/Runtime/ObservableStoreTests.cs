// ReSharper disable AccessToDisposedClosure
// ReSharper disable DisposeOnUsingVariable

#nullable enable

using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using R3;

namespace Macaron.Reactor.Tests
{
    public sealed class ObservableStoreTests
    {
        [Test]
        public void State_WhenSubscribedAfterDispatch_ReplaysLatestAndPublishesEqualCommits()
        {
            using var store = new ObservableStore<int, int>(
                update: static (_, intent) => TransitionResult<int>.Commit(intent),
                initialState: 0
            );
            var states = new List<int>();

            store.Dispatch(2);

            using var subscription = store.State.Subscribe(states.Add);

            store.Dispatch(2);

            Assert.That(store.State.CurrentValue, Is.EqualTo(2));
            Assert.That(states, Is.EqualTo(new[] { 2, 2 }));
        }

        [Test]
        public void State_WhenSubscribedDuringCommitNotification_ReceivesThatStateOnce()
        {
            using var store = new ObservableStore<int, int>(
                update: static (_, intent) => TransitionResult<int>.Commit(intent),
                initialState: 0
            );
            var states = new List<int>();
            using var nestedSubscription = new SingleAssignmentDisposable();
            using var existingSubscription = store.State.Subscribe(state =>
            {
                if (state == 1)
                {
                    nestedSubscription.Disposable = store.State.Subscribe(states.Add);
                }
            });

            store.Dispatch(1);
            store.Dispatch(2);

            Assert.That(states, Is.EqualTo(new[] { 1, 2 }));
        }

        [Test]
        public void State_WhenInitialObserverDispatches_RegistersBeforePublishingStateAndEffects()
        {
            using var store = new ObservableStore<int, int, int>(
                update: static (_, intent, effects) =>
                {
                    effects.Enqueue(intent);
                    return TransitionResult<int, int>.Commit(intent);
                },
                initialState: 0
            );
            var notifications = new List<string>();
            using var effects = store.Effects.Subscribe(effect => notifications.Add($"Effect {effect}"));
            using var states = store.State.Subscribe(state =>
            {
                notifications.Add($"State {state}");

                if (state == 0)
                {
                    store.Dispatch(1);
                    notifications.Add($"After dispatch {store.State.CurrentValue}");
                }
            });

            Assert.That(store.State.CurrentValue, Is.EqualTo(1));
            Assert.That(notifications, Is.EqualTo(new[] { "State 0", "After dispatch 0", "State 1", "Effect 1" }));
        }

        [Test]
        public void State_WhenInitialObserverSubscribesAgain_WaitsForTheOuterSubscription()
        {
            using var store = new ObservableStore<int, int>(
                update: static (_, intent) => TransitionResult<int>.Commit(intent),
                initialState: 0
            );
            var outerStates = new List<int>();
            var nestedStates = new List<int>();
            using var outerSubscription = store.State.Subscribe(state =>
            {
                outerStates.Add(state);

                if (state == 0)
                {
                    using var nestedSubscription = store.State.Subscribe(nestedState =>
                    {
                        nestedStates.Add(nestedState);
                        store.Dispatch(1);
                    });
                }
            });

            Assert.That(outerStates, Is.EqualTo(new[] { 0, 1 }));
            Assert.That(nestedStates, Is.EqualTo(new[] { 0 }));
        }

        [Test]
        public void State_WhenInitialObserverCompletesPendingCommand_RegistersBeforePublishingFollowUp()
        {
            var completion = new TaskCompletionSource<Cmd<int>>();
            var operation = Cmd.Defer<int>(async (_, _) => await completion.Task);
            var followUp = Cmd.Apply<int>(static state => TransitionResult<int>.Commit(state + 10));
            using var store = new ObservableStore<int, int>(
                update: (_, intent) => TransitionResult<int>.Commit(intent, then: operation),
                initialState: 0
            );
            var states = new List<int>();

            store.Dispatch(1);

            using var subscription = store.State.Subscribe(state =>
            {
                states.Add(state);

                if (state == 1)
                {
                    completion.TrySetResult(followUp);
                }
            });

            Assert.That(store.State.CurrentValue, Is.EqualTo(11));
            Assert.That(states, Is.EqualTo(new[] { 1, 11 }));
        }

        [Test]
        public void Effects_WhenSubscribedAfterAnEmission_ReceivesOnlyNewEffectsUntilUnsubscribed()
        {
            using var store = new ObservableStore<int, int, int>(
                update: static (_, intent, effects) =>
                {
                    effects.Enqueue(intent);
                    return TransitionResult<int, int>.None;
                },
                initialState: 0
            );
            var allEffects = new List<int>();
            var laterEffects = new List<int>();
            using var all = store.Effects.Subscribe(allEffects.Add);

            store.Dispatch(1);

            using (store.Effects.Subscribe(laterEffects.Add))
            {
                store.Dispatch(2);
            }

            store.Dispatch(3);

            Assert.That(allEffects, Is.EqualTo(new[] { 1, 2, 3 }));
            Assert.That(laterEffects, Is.EqualTo(new[] { 2 }));
        }

        [Test]
        public void Dispose_CompletesBothStreamsForCurrentAndLateSubscribers()
        {
            using var store = new ObservableStore<int, int, int>(
                update: static (_, intent) => TransitionResult<int, int>.Commit(intent),
                initialState: 0
            );
            var stateCompletions = new List<Result>();
            var effectCompletions = new List<Result>();
            var lateStates = new List<int>();
            var lateEffects = new List<int>();
            using var state = store.State.Subscribe(_ => { }, stateCompletions.Add);
            using var effects = store.Effects.Subscribe(_ => { }, effectCompletions.Add);

            store.Dispatch(2);
            store.Dispose();

            using var lateState = store.State.Subscribe(lateStates.Add, stateCompletions.Add);
            using var lateEffect = store.Effects.Subscribe(lateEffects.Add, effectCompletions.Add);

            Assert.That(store.State.CurrentValue, Is.EqualTo(2));
            Assert.That(stateCompletions, Is.EqualTo(new[] { Result.Success, Result.Success }));
            Assert.That(effectCompletions, Is.EqualTo(new[] { Result.Success, Result.Success }));
            Assert.That(lateStates, Is.EqualTo(new[] { 2 }));
            Assert.That(lateEffects, Is.Empty);
        }

        [Test]
        public void Dispose_WhenCancellationAndStreamCompletionFail_PreservesBothFailures()
        {
            var completionSource = new TaskCompletionSource<Cmd<int>>();
            var cancellationFailure = new ApplicationException("Cancellation callback failed.");
            var streamCompletionFailure = new InvalidOperationException("State subscription disposal failed.");
            var operation = Cmd.Defer<int>(async (_, token) =>
            {
                token.Register(() => throw cancellationFailure);

                return await completionSource.Task;
            });
            using var store = new ObservableStore<int, int, int>(
                update: (_, _) => TransitionResult<int, int>.Then(operation),
                initialState: 0
            );
            using var state = store
                .State
                .Do(onDispose: () => throw streamCompletionFailure)
                .Subscribe(static _ => { });

            store.Dispatch(1);

            var previousExceptionHandler = ObservableSystem.GetUnhandledExceptionHandler();

            ObservableSystem.RegisterUnhandledExceptionHandler(static exception => throw exception);

            AggregateException? thrown;

            try
            {
                thrown = Assert.Throws<AggregateException>(store.Dispose);
            }
            finally
            {
                ObservableSystem.RegisterUnhandledExceptionHandler(previousExceptionHandler);

                completionSource.TrySetCanceled();
            }

            Assert.That(thrown!.InnerExceptions, Has.Count.EqualTo(2));
            Assert.That(thrown.InnerExceptions[0], Is.TypeOf<AggregateException>());
            Assert.That(thrown.InnerExceptions[1], Is.SameAs(streamCompletionFailure));

            var cancellationFailures = (AggregateException)thrown.InnerExceptions[0];

            Assert.That(cancellationFailures.InnerExceptions, Is.EqualTo(new[] { cancellationFailure }));
            Assert.Throws<ObjectDisposedException>(() => store.Dispatch(2));
        }

        [Test]
        public void Dispose_ReleasesEffectSubscriberWhileEffectsIsStillReachable()
        {
            using var store = new ObservableStore<int, int, int>(
                update: static (_, _) => TransitionResult<int, int>.None,
                initialState: 0
            );
            var effects = store.Effects;
            var subscriber = SubscribeWithList(effects);

            store.Dispose();
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();

            var isSubscriberAlive = subscriber.TryGetTarget(out _);

            GC.KeepAlive(effects);

            Assert.That(isSubscriberAlive, Is.False);

            #region Local Functions
            [MethodImpl(MethodImplOptions.NoInlining)]
            static WeakReference<List<int>> SubscribeWithList(Observable<int> source)
            {
                var receivedEffects = new List<int>();

                source.Subscribe(receivedEffects.Add);

                return new WeakReference<List<int>>(receivedEffects);
            }
            #endregion
        }

        [Test]
        public void Effects_WhenSubscribedFromAnotherThreadDuringCompletion_CompletesImmediately()
        {
            using var store = new ObservableStore<int, int, int>(
                update: static (_, _) => TransitionResult<int, int>.None,
                initialState: 0
            );
            var effects = store.Effects;
            Task<Result?>? lateSubscription = null;
            var finishedDuringCompletion = false;
            using var subscription = effects.Subscribe(
                onNext: static _ => { },
                onCompleted: _ =>
                {
                    lateSubscription = Task.Run(() =>
                    {
                        Result? completion = null;
                        using var late = effects.Subscribe(
                            onNext: static _ => { },
                            onCompleted: result => completion = result
                        );

                        return completion;
                    });
                    finishedDuringCompletion = lateSubscription.Wait(TimeSpan.FromSeconds(5));
                }
            );

            store.Dispose();

            Assert.That(finishedDuringCompletion, Is.True);
            Assert.That(lateSubscription!.GetAwaiter().GetResult(), Is.EqualTo(Result.Success));
        }

        [Test]
        public void Dispose_WhenCalledFromInitialObserver_DiscardsQueuedDispatchAndCompletesState()
        {
            using var store = new ObservableStore<int, int>(
                update: static (_, intent) => TransitionResult<int>.Commit(intent),
                initialState: 0
            );
            var states = new List<int>();
            var completions = new List<Result>();
            var canDispose = false;
            using var subscription = store.State.Subscribe(
                onNext: state =>
                {
                    states.Add(state);
                    store.Dispatch(1);
                    canDispose = store.CanDispose;
                    store.Dispose();
                },
                onCompleted: completions.Add
            );

            Assert.That(store.State.CurrentValue, Is.Zero);
            Assert.That(canDispose, Is.True);
            Assert.That(states, Is.EqualTo(new[] { 0 }));
            Assert.That(completions, Is.EqualTo(new[] { Result.Success }));
            Assert.Throws<ObjectDisposedException>(() => store.Dispatch(2));
        }

        [Test]
        public void PendingOperations_WithoutLocalHandlers_UseCurrentGlobalHandlerAcrossStoreTypes()
        {
            var stateCompletion = new TaskCompletionSource<Cmd<int>>();
            var effectCompletion = new TaskCompletionSource<Cmd<int, string>>();
            var stateFailure = new ApplicationException("State command failed.");
            var effectFailure = new ApplicationException("Effect command failed.");
            using var store = new Store<int, int>(
                update: (_, _) => TransitionResult<int>.Then(async (_, _) => await stateCompletion.Task),
                initialState: 0
            );
            using var observable = new ObservableStore<int, int, string>(
                update: (_, _) => TransitionResult<int, string>.Then(async (_, _) => await effectCompletion.Task),
                initialState: 0
            );
            var reported = new List<Exception>();
            var previousHandler = Store.UnhandledExceptionHandler;

            store.Dispatch(1);
            observable.Dispatch(1);

            Store.UnhandledExceptionHandler = reported.Add;

            try
            {
                stateCompletion.TrySetException(stateFailure);
                effectCompletion.TrySetException(effectFailure);
            }
            finally
            {
                Store.UnhandledExceptionHandler = previousHandler;
            }

            Assert.That(reported, Is.EqualTo(new[] { stateFailure, effectFailure }));
            Assert.That(store.IsFaulted, Is.True);
            Assert.That(observable.IsFaulted, Is.True);
            Assert.Throws<InvalidOperationException>(() => store.Dispatch(2));
            Assert.Throws<InvalidOperationException>(() => observable.Dispatch(2));
        }

        [Test]
        public void Dispatch_WhenSchedulerThrowsCancellation_ReportsOriginalExceptionAndFaultsStore()
        {
            // async 람다가 소유 스레드로 먼저 복귀하지 않도록 각 프로바이더의 작업을 직접 반환한다.
#if REACTOR_UNITASK
            var completion = new Cysharp.Threading.Tasks.UniTaskCompletionSource<Cmd<int>>();
            var operation = Cmd.Defer<int>((_, _) => completion.Task);
#elif REACTOR_AWAITABLE
            var completion = new UnityEngine.AwaitableCompletionSource<Cmd<int>>();
            var operation = Cmd.Defer<int>((_, _) => completion.Awaitable);
#else
            var completion = new TaskCompletionSource<Cmd<int>>();
            var operation = Cmd.Defer<int>((_, _) => new ValueTask<Cmd<int>>(completion.Task));
#endif
            var cancellation = new OperationCanceledException("Scheduling was canceled.");
            var reported = new List<Exception>();
            using var store = new ObservableStore<int, int>(
                update: (_, intent) => intent == 1
                    ? TransitionResult<int>.Then(operation)
                    : TransitionResult<int>.Commit(intent),
                initialState: 0,
                scheduleAsyncCompletion: _ => throw cancellation,
                reportUnhandledException: reported.Add
            );

            var context = SynchronizationContext.Current;
            var followUp = Cmd.Apply<int>(state => TransitionResult<int>.Commit(state + 1));

            try
            {
                SynchronizationContext.SetSynchronizationContext(null);
                store.Dispatch(1);
            }
            finally
            {
                SynchronizationContext.SetSynchronizationContext(context);
            }

            Task.Run(() => completion.TrySetResult(followUp)).GetAwaiter().GetResult();

            Assert.That(reported, Is.EqualTo(new[] { cancellation }));
            Assert.That(store.State.CurrentValue, Is.Zero);
            Assert.That(store.IsFaulted, Is.True);
            Assert.That(store.CanDispose, Is.True);
            Assert.Throws<InvalidOperationException>(() => store.Dispatch(2));
        }

        [Test]
        public void State_WhenPendingCommandFailsInInitialObserver_DiscardsQueuedIntentAndCompletesOnlyOnDispose()
        {
            var completion = new TaskCompletionSource<Cmd<int, int>>();
            var operation = Cmd.Defer<int, int>(async (_, _) => await completion.Task);
            var failure = new InvalidOperationException("The pending command failed.");
            var reportedFailures = new List<Exception>();
            using var store = new ObservableStore<int, int, int>(
                update: (_, intent) => TransitionResult<int, int>.Commit(intent, then: operation),
                initialState: 0,
                reportUnhandledException: reportedFailures.Add
            );
            var notifications = new List<string>();
            using var effects = store.Effects.Subscribe(_ => { }, _ => notifications.Add("Effects completed"));

            store.Dispatch(1);

            using var states = store.State.Subscribe(
                onNext: _ =>
                {
                    store.Dispatch(2);
                    completion.TrySetException(failure);
                    notifications.Add("Initial callback finished");
                },
                onCompleted: _ => notifications.Add("State completed")
            );

            Assert.That(reportedFailures, Is.EqualTo(new[] { failure }));
            Assert.That(store.IsFaulted, Is.True);
            Assert.That(store.State.CurrentValue, Is.EqualTo(1));
            Assert.That(notifications, Is.EqualTo(new[] { "Initial callback finished" }));
            Assert.Throws<InvalidOperationException>(() => store.Dispatch(2));

            store.Dispose();

            Assert.That(
                notifications,
                Is.EqualTo(new[] { "Initial callback finished", "State completed", "Effects completed" })
            );
            Assert.Throws<ObjectDisposedException>(() => store.Dispatch(2));
        }

        [Test]
        public void FaultedStore_AllowsNewSubscribersAndCompletesOnExplicitDisposal()
        {
            var failure = new ApplicationException("Update failed.");
            using var store = new ObservableStore<int, int, string>(
                update: (_, intent) => intent == 1 ? TransitionResult<int, string>.Commit(intent) : throw failure,
                initialState: 0
            );
            IObservableStore<int, int> view = store;
            var states = new List<int>();
            var effects = new List<string>();
            var completions = new List<Result>();

            store.Dispatch(1);
            var thrown = Assert.Throws<ApplicationException>(() => store.Dispatch(2));
            using var state = view.State.Subscribe(states.Add, completions.Add);
            using var effect = store.Effects.Subscribe(effects.Add, completions.Add);

            Assert.That(thrown, Is.SameAs(failure));
            Assert.That(view.IsFaulted, Is.True);
            Assert.That(store.CanDispose, Is.True);
            Assert.That(states, Is.EqualTo(new[] { 1 }));
            Assert.That(effects, Is.Empty);
            Assert.That(completions, Is.Empty);

            store.Dispose();

            Assert.That(completions, Is.EqualTo(new[] { Result.Success, Result.Success }));
            Assert.That(view.IsFaulted, Is.False);
            Assert.That(store.CanDispose, Is.False);
        }
    }
}
