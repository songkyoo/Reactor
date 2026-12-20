#nullable enable

using System.Threading;

#if REACTOR_UNITASK && REACTOR_AWAITABLE
#error Define either REACTOR_UNITASK or REACTOR_AWAITABLE, not both.
#endif

#if REACTOR_UNITASK
using Cysharp.Threading.Tasks;
#elif REACTOR_AWAITABLE
using UnityEngine;
#else
using System.Threading.Tasks;
#endif

namespace Macaron.Reactor
{
    /// <include file="../Documentation~/Macaron.Reactor.xml" path="doc/members/member[@name='T:Macaron.Reactor.AsyncOperation`1']/*" />
#if REACTOR_UNITASK
    public delegate UniTask<Cmd<TState>> AsyncOperation<TState>(
#elif REACTOR_AWAITABLE
    public delegate Awaitable<Cmd<TState>> AsyncOperation<TState>(
#else
    public delegate ValueTask<Cmd<TState>> AsyncOperation<TState>(
#endif
        TState state,
        CancellationToken cancellationToken
    )
        where TState : notnull;
}
