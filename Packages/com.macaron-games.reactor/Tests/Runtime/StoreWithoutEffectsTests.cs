// ReSharper disable DisposeOnUsingVariable

#nullable enable

using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using NUnit.Framework;

using static Macaron.Reactor.TransitionResult<int>;

namespace Macaron.Reactor.Tests
{
    public sealed class StoreWithoutEffectsTests
    {
        [Test]
        public void Dispatch_WhenUpdateReturnsDefault_KeepsStateWithoutCommitting()
        {
            const int initialState = 7;
            using var store = new Store<int, string>(
                update: static (_, _) => default,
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
        public void Dispatch_WhenAsyncCommandCompletes_AppliesFollowUpAfterScheduledCallback()
        {
            var completion = new UniTaskCompletionSource<Cmd<int>>();
            var operation = Cmd.Async<int>((_, _) => completion.Task);
            var followUp = Cmd.Sync<int>(static state => Commit(state * 10));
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
            var completion = new UniTaskCompletionSource<Cmd<int>>();
            var operationToken = CancellationToken.None;
            var operation = Cmd.Async<int>((_, cancellationToken) =>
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
