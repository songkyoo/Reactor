#nullable enable

using System;

namespace Macaron.Reactor
{
    public delegate TransitionResult<TState, TEffect> Transition<TState, TEffect>(
        TState state,
        Action<TEffect> emitEffect
    )
        where TState : notnull
        where TEffect : notnull;
}
