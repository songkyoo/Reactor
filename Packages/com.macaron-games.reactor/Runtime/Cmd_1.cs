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
        public static implicit operator Cmd<TState>(Transition<TState> transition)
        {
            return new Cmd<TState>(tag: 1, transition);
        }

        public static implicit operator Cmd<TState>(AsyncOperation<TState> asyncOperation)
        {
            return new Cmd<TState>(tag: 2, asyncOperation);
        }
        #endregion

        #region Operator Overloadings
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

        #region Properties
        internal int Tag => _tag;

        public bool IsNone => _fn is null;

        public bool IsSync => _tag == 1;

        public bool IsAsync => _tag == 2;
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
            return new Cmd<TState, TEffect>(Tag, _fn);
        }
        #endregion
    }
}
