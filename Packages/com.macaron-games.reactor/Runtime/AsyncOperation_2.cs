#nullable enable

using System.Threading;
using Cysharp.Threading.Tasks;

namespace Macaron.Reactor
{
    public delegate UniTask<Cmd<TState, TEffect>> AsyncOperation<TState, TEffect>(
        TState state,
        CancellationToken cancellationToken
    )
        where TState : notnull
        where TEffect : notnull;
}
