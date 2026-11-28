#nullable enable

using System;

namespace Macaron.Reactor
{
    public interface IStore<out TState, in TIntent, out TEffect> : IStore<TState, TIntent>
        where TState : notnull
        where TIntent : notnull
        where TEffect : notnull
    {
        event Action<TEffect>? EffectEmitted;
    }
}
