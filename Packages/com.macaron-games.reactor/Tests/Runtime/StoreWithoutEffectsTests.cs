// ReSharper disable DisposeOnUsingVariable

#nullable enable

using System;
using System.Collections.Generic;
using System.Threading;
using NUnit.Framework;

using static Macaron.Reactor.TransitionResult<int>;

namespace Macaron.Reactor.Tests
{
    public sealed class StoreWithoutEffectsTests
    {
        [Test]
        public void Dispatch_WhenUpdateReturnsNone_KeepsStateWithoutCommitting()
        {
            const int initialState = 7;
            using var store = new Store<int, string>(
                update: static (_, _) => None,
                initialState
            );
            IStore<int, string> view = store;
            var committedStates = new List<int>();

            view.StateCommitted += committedStates.Add;

            view.Dispatch("skip");

            Assert.That(view.CurrentState, Is.EqualTo(initialState));
            Assert.That(committedStates, Is.Empty);
        }

        [Test]
        public void Dispatch_WhenFollowUpReturnsNone_ReadsCurrentStateWithoutCommitting()
        {
            var observedStates = new List<int>();
            var committedStates = new List<int>();
            using var store = new Store<int, int>(
                update: (_, _) => Then(state =>
                {
                    observedStates.Add(state);
                    return None;
                }),
                initialState: 7
            );

            store.StateCommitted += committedStates.Add;

            store.Dispatch(1);

            Assert.That(observedStates, Is.EqualTo(new[] { 7 }));
            Assert.That(committedStates, Is.Empty);
        }

        [Test]
        public void Dispatch_WhenThenLambdaReturnsCommit_AppliesTransitionResult()
        {
            using var store = new Store<int, int>(
                update: static (_, _) => Then(state => Commit(state + 1)),
                initialState: 7
            );

            store.Dispatch(1);

            Assert.That(store.CurrentState, Is.EqualTo(8));
        }

        [Test]
        public void Dispatch_WhenCommitQueuesTransition_RunsItWithStateAtExecution()
        {
            const int intentWithFollowUp = 2;
            var notifications = new List<(string Kind, int State)>();
            using var store = new Store<int, int>(
                update: (state, intent) =>
                {
                    var nextState = state + intent;
                    if (intent == intentWithFollowUp)
                    {
                        return Commit(nextState, then: current =>
                        {
                            notifications.Add(("follow-up", current));
                            return None;
                        });
                    }

                    return Commit(nextState);
                },
                initialState: 3
            );

            store.StateCommitted += state =>
            {
                notifications.Add(("commit", state));
                if (state == 5)
                {
                    store.Dispatch(3);
                }
            };

            store.Dispatch(intentWithFollowUp);

            Assert.That(notifications, Is.EqualTo(new[] { ("commit", 5), ("commit", 8), ("follow-up", 8) }));
        }

        [Test]
        public void Dispatch_WhenAsyncCommandCompletes_AppliesFollowUpAfterScheduledCallback()
        {
            var completion = new OperationCompletionSource<Cmd<int>>();
            var operation = Cmd.Defer<int>((_, _) => completion.Task);
            var followUp = Cmd.Apply<int>(static state => Commit(state * 10));
            var callbacks = new Queue<Action>();
            using var store = new Store<int, int>(
                update: (state, intent) => Commit(
                    state + intent,
                    then: intent == 1 ? operation : Cmd<int>.None
                ),
                initialState: 0,
                scheduleAsyncCompletion: callbacks.Enqueue
            );
            var committedStates = new List<int>();

            store.StateCommitted += committedStates.Add;

            store.Dispatch(1);
            store.Dispatch(2);
            completion.TrySetResult(followUp);

            Assert.That(store.CurrentState, Is.EqualTo(3));
            Assert.That(callbacks, Has.Count.EqualTo(1));

            var resume = callbacks.Dequeue();

            resume();

            store.StateCommitted -= committedStates.Add;

            store.Dispatch(2);

            Assert.That(store.CurrentState, Is.EqualTo(32));
            Assert.That(committedStates, Is.EqualTo(new[] { 1, 3, 30 }));
        }

        [Test]
        public void Dispose_WithPendingCommand_CancelsItsTokenAndRejectsDispatch()
        {
            var completion = new OperationCompletionSource<Cmd<int>>();
            var operationToken = CancellationToken.None;
            var operation = Cmd.Defer<int>((_, cancellationToken) =>
            {
                operationToken = cancellationToken;

                return completion.Task;
            });
            using var store = new Store<int, int>(
                update: (state, intent) => Commit(state + intent, then: operation),
                initialState: 0
            );

            store.Dispatch(1);
            store.Dispose();

            completion.TrySetCanceled(operationToken);

            Assert.That(operationToken.IsCancellationRequested, Is.True);
            Assert.Throws<ObjectDisposedException>(() => store.Dispatch(2));
        }
    }
}
