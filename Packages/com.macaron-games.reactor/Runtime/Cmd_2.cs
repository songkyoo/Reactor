#nullable enable

using System;
using Unity.Burst;

namespace Macaron.Reactor
{
    public readonly struct Cmd<TState, TEffect> : IEquatable<Cmd<TState, TEffect>>
        where TState : notnull
        where TEffect : notnull
    {
        #region Static
        public static readonly Cmd<TState, TEffect> None = default;
        #endregion

        #region Conversion Operators
        public static implicit operator Cmd<TState, TEffect>(Action<TState> action)
        {
            return new Cmd<TState, TEffect>(Cmd.StateActionTag, action);
        }

        public static implicit operator Cmd<TState, TEffect>(Action<TState, Action<TEffect>> action)
        {
            return new Cmd<TState, TEffect>(Cmd.EffectActionTag, action);
        }

        public static implicit operator Cmd<TState, TEffect>(Transition<TState> transition)
        {
            return new Cmd<TState, TEffect>(Cmd.StateTransitionTag, transition);
        }

        public static implicit operator Cmd<TState, TEffect>(Transition<TState, TEffect> transition)
        {
            return new Cmd<TState, TEffect>(Cmd.EffectTransitionTag, transition);
        }

        public static implicit operator Cmd<TState, TEffect>(AsyncOperation<TState> asyncOperation)
        {
            return new Cmd<TState, TEffect>(Cmd.StateAsyncOperationTag, asyncOperation);
        }

        public static implicit operator Cmd<TState, TEffect>(AsyncOperation<TState, TEffect> asyncOperation)
        {
            return new Cmd<TState, TEffect>(Cmd.EffectAsyncOperationTag, asyncOperation);
        }

        public static implicit operator Cmd<TState, TEffect>(Cmd<TState> cmd)
        {
            return cmd.To<TEffect>();
        }
        #endregion

        #region Operator Overloading
        public static bool operator ==(Cmd<TState, TEffect> left, Cmd<TState, TEffect> right)
        {
            return left.Equals(right);
        }

        public static bool operator !=(Cmd<TState, TEffect> left, Cmd<TState, TEffect> right)
        {
            return !(left == right);
        }
        #endregion

        #region  Fields
        private readonly int _tag;
        private readonly Delegate? _fn;
        #endregion

        #region Properties
        internal int Tag => _tag;

        public bool IsNone => _fn is null;

        public bool IsSync => _tag
            is Cmd.StateActionTag or Cmd.EffectActionTag
            or Cmd.StateTransitionTag or Cmd.EffectTransitionTag;

        public bool IsAsync => _tag
            is Cmd.StateAsyncOperationTag or Cmd.EffectAsyncOperationTag;
        #endregion

        #region Constructors
        internal Cmd(int tag, Delegate? fn)
        {
            _tag = tag;
            _fn = fn;
        }
        #endregion

        #region Overrides
        [BurstDiscard]
        public override bool Equals(object? obj)
        {
            return obj is Cmd<TState, TEffect> other && Equals(other);
        }

        [BurstDiscard]
        public override int GetHashCode()
        {
            return _fn != null ? _fn.GetHashCode() : 0;
        }
        #endregion

        #region IEquatable<Cmd<TState, TEffect>> Members
        [BurstDiscard]
        public bool Equals(Cmd<TState, TEffect> other)
        {
            return Equals(_fn, other._fn);
        }
        #endregion

        #region Methods
        internal TDelegate Get<TDelegate>()
            where TDelegate : Delegate
        {
            // Store는 명령의 태그를 읽고 그에 맞는 타입의 델리게이트를 호출한다.
            return (TDelegate)_fn!;
        }
        #endregion
    }
}
