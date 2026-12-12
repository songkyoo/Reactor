#nullable enable

using System;

namespace Macaron.Reactor
{
    partial class Store<TState, TIntent, TEffect>
    {
        private readonly struct UpdateHandler
        {
            #region Fields
            private readonly int _tag;
            private readonly Delegate _fn;
            #endregion

            #region Constructors
            public UpdateHandler(Func<TState, TIntent, TransitionResult<TState, TEffect>> fn)
            {
                _tag = 1;
                _fn = fn;
            }

            public UpdateHandler(Update<TState, TIntent, TEffect> fn)
            {
                _tag = 2;
                _fn = fn;
            }
            #endregion

            #region Methods
            public TransitionResult<TState, TEffect> Handle(TState state, TIntent intent, Effects<TEffect> effects)
            {
                if (_tag is 1)
                {
                    var fn = (Func<TState, TIntent, TransitionResult<TState, TEffect>>)_fn;

                    return fn(state, intent);
                }
                else if (_tag is 2)
                {
                    var fn = (Update<TState, TIntent, TEffect>)_fn;

                    return fn(state, intent, effects);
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
