#nullable enable

using System.Threading;

#if REACTOR_UNITASK
using Cysharp.Threading.Tasks;
#elif REACTOR_AWAITABLE
using UnityEngine;
#else
using System.Threading.Tasks;
#endif

namespace Macaron.Reactor
{
    /// <include file="../Documentation~/Macaron.Reactor.xml" path="doc/members/member[@name='T:Macaron.Reactor.AsyncOperation`2']/*" />
#if REACTOR_UNITASK
    public delegate UniTask<Cmd<TState, TEffect>> AsyncOperation<TState, TEffect>(
#elif REACTOR_AWAITABLE
    public delegate Awaitable<Cmd<TState, TEffect>> AsyncOperation<TState, TEffect>(
#else
    public delegate ValueTask<Cmd<TState, TEffect>> AsyncOperation<TState, TEffect>(
#endif
        TState state,
        CancellationToken cancellationToken
    )
        where TState : notnull
        where TEffect : notnull;
}
