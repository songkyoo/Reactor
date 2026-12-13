#nullable enable

using System;
using Unity.Burst;

namespace Macaron.Reactor
{
    /// <include file="../Documentation~/Macaron.Reactor.xml" path="doc/members/member[@name='T:Macaron.Reactor.Cmd`1']/*" />
    public readonly struct Cmd<TState> : IEquatable<Cmd<TState>>
        where TState : notnull
    {
        #region Static
        /// <include file="../Documentation~/Macaron.Reactor.xml" path="doc/members/member[@name='F:Macaron.Reactor.Cmd`1.None']/*" />
        public static readonly Cmd<TState> None = default;
        #endregion

        #region Conversion Operators
        /// <include file="../Documentation~/Macaron.Reactor.xml" path="doc/members/member[@name='M:Macaron.Reactor.Cmd`1.op_Implicit(Macaron.Reactor.Transition{`0})~Macaron.Reactor.Cmd{`0}']/*" />
        public static implicit operator Cmd<TState>(Transition<TState> transition)
        {
            return new Cmd<TState>(Cmd.StateTransitionTag, transition);
        }

        /// <include file="../Documentation~/Macaron.Reactor.xml" path="doc/members/member[@name='M:Macaron.Reactor.Cmd`1.op_Implicit(Macaron.Reactor.AsyncOperation{`0})~Macaron.Reactor.Cmd{`0}']/*" />
        public static implicit operator Cmd<TState>(AsyncOperation<TState> asyncOperation)
        {
            return new Cmd<TState>(Cmd.StateAsyncOperationTag, asyncOperation);
        }
        #endregion

        #region Operator Overloading
        /// <include file="../Documentation~/Macaron.Reactor.xml" path="doc/members/member[@name='M:Macaron.Reactor.Cmd`1.op_Equality(Macaron.Reactor.Cmd{`0},Macaron.Reactor.Cmd{`0})']/*" />
        public static bool operator ==(Cmd<TState> left, Cmd<TState> right)
        {
            return left.Equals(right);
        }

        /// <include file="../Documentation~/Macaron.Reactor.xml" path="doc/members/member[@name='M:Macaron.Reactor.Cmd`1.op_Inequality(Macaron.Reactor.Cmd{`0},Macaron.Reactor.Cmd{`0})']/*" />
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
        /// <include file="../Documentation~/Macaron.Reactor.xml" path="doc/members/member[@name='M:Macaron.Reactor.Cmd`1.Equals(System.Object)']/*" />
        [BurstDiscard]
        public override bool Equals(object? obj)
        {
            return obj is Cmd<TState> other && Equals(other);
        }

        /// <include file="../Documentation~/Macaron.Reactor.xml" path="doc/members/member[@name='M:Macaron.Reactor.Cmd`1.GetHashCode']/*" />
        [BurstDiscard]
        public override int GetHashCode()
        {
            return _fn != null ? _fn.GetHashCode() : 0;
        }
        #endregion

        #region IEquatable<Cmd<TState>> Interface
        /// <include file="../Documentation~/Macaron.Reactor.xml" path="doc/members/member[@name='M:Macaron.Reactor.Cmd`1.Equals(Macaron.Reactor.Cmd{`0})']/*" />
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
