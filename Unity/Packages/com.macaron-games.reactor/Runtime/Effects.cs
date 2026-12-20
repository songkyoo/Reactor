#nullable enable

using System.Collections.Generic;

namespace Macaron.Reactor
{
    /// <include file="../Documentation~/Macaron.Reactor.xml" path="doc/members/member[@name='T:Macaron.Reactor.Effects`1']/*" />
    public readonly ref struct Effects<TEffect>
        where TEffect : notnull
    {
        private readonly Queue<TEffect> _pendingEffects;

        internal Effects(Queue<TEffect> pendingEffects)
        {
            _pendingEffects = pendingEffects;
        }

        /// <include file="../Documentation~/Macaron.Reactor.xml" path="doc/members/member[@name='M:Macaron.Reactor.Effects`1.Enqueue(`0)']/*" />
        public void Enqueue(TEffect effect)
        {
            _pendingEffects.Enqueue(effect);
        }
    }
}
