#nullable enable

using System;

namespace Macaron.Reactor
{
    partial class Store<TState, TIntent, TEffect>
    {
        private readonly struct Update
        {
            #region Fields
            private readonly int _tag;
            private readonly Delegate _fn;
            #endregion

            #region Constructors
            public Update(Func<TState, TIntent, TransitionResult<TState, TEffect>> fn)
            {
                _tag = 1;
                _fn = fn;
            }

            public Update(Func<TState, TIntent, Action<TEffect>, TransitionResult<TState, TEffect>> fn)
            {
                _tag = 2;
                _fn = fn;
            }
            #endregion

            #region Methods
            public TransitionResult<TState, TEffect> Invoke(TState state, TIntent intent, Action<TEffect> emitEffect)
            {
                if (_tag is 1)
                {
                    var fn = ((Func<TState, TIntent, TransitionResult<TState, TEffect>>)_fn);

                    return fn(state, intent);
                }
                else if (_tag is 2)
                {
                    var fn = ((Func<TState, TIntent, Action<TEffect>, TransitionResult<TState, TEffect>>)_fn);

                    return fn(state, intent, emitEffect);
                }
                else
                {
                    throw new InvalidOperationException($"Cannot execute an update with tag {_tag}.");
                }
            }
            #endregion
        }
    }
}
