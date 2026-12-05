#nullable enable

using System;
using Unity.Burst;

namespace Macaron.Reactor
{
    public readonly struct Cmd<TState> : IEquatable<Cmd<TState>>
        where TState : notnull
    {
        #region Static
        public static readonly Cmd<TState> None = default;
        #endregion

        #region Conversion Operators
        public static implicit operator Cmd<TState>(Action<TState> action)
        {
            return new Cmd<TState>(Cmd.StateActionTag, action);
        }

        public static implicit operator Cmd<TState>(Transition<TState> transition)
        {
            return new Cmd<TState>(Cmd.StateTransitionTag, transition);
        }

        public static implicit operator Cmd<TState>(AsyncOperation<TState> asyncOperation)
        {
            return new Cmd<TState>(Cmd.StateAsyncOperationTag, asyncOperation);
        }
        #endregion

        #region Operator Overloading
        public static bool operator ==(Cmd<TState> left, Cmd<TState> right)
        {
            return left.Equals(right);
        }

        public static bool operator !=(Cmd<TState> left, Cmd<TState> right)
        {
            return !(left == right);
        }
        #endregion

        #region Fields
        private readonly int _tag;
        private readonly Delegate? _fn;
        #endregion

        #region Constructors
        internal Cmd(int tag, Delegate fn)
        {
            _tag = tag;
            _fn = fn;
        }
        #endregion

        #region Overrides
        [BurstDiscard]
        public override bool Equals(object? obj)
        {
            return obj is Cmd<TState> other && Equals(other);
        }

        [BurstDiscard]
        public override int GetHashCode()
        {
            return _fn != null ? _fn.GetHashCode() : 0;
        }
        #endregion

        #region IEquatable<Cmd<TState>> Interface
        [BurstDiscard]
        public bool Equals(Cmd<TState> other)
        {
            return Equals(_fn, other._fn);
        }
        #endregion

        #region Methods
        internal Cmd<TState, TEffect> To<TEffect>()
            where TEffect : notnull
        {
            return new Cmd<TState, TEffect>(_tag, _fn);
        }
        #endregion
    }
}
