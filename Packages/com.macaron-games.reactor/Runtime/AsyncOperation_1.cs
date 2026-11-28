#nullable enable

using System.Threading;
using Cysharp.Threading.Tasks;

namespace Macaron.Reactor
{
    public delegate UniTask<Cmd<TState>> AsyncOperation<TState>(TState state, CancellationToken cancellationToken)
        where TState : notnull;
}
