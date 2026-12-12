#nullable enable

using System.Collections.Generic;

namespace Macaron.Reactor
{
    public readonly ref struct Effects<TEffect>
        where TEffect : notnull
    {
        private readonly Queue<TEffect> _pendingEffects;

        internal Effects(Queue<TEffect> pendingEffects)
        {
            _pendingEffects = pendingEffects;
        }

        public void Enqueue(TEffect effect)
        {
            _pendingEffects.Enqueue(effect);
        }
    }
}
