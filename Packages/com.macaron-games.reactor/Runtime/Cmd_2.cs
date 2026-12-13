#nullable enable

using System;
using Unity.Burst;

namespace Macaron.Reactor
{
    /// <include file="../Documentation~/Macaron.Reactor.xml" path="doc/members/member[@name='T:Macaron.Reactor.Cmd`2']/*" />
    public readonly struct Cmd<TState, TEffect> : IEquatable<Cmd<TState, TEffect>>
        where TState : notnull
        where TEffect : notnull
    {
        #region Static
        /// <include file="../Documentation~/Macaron.Reactor.xml" path="doc/members/member[@name='F:Macaron.Reactor.Cmd`2.None']/*" />
        public static readonly Cmd<TState, TEffect> None = default;
        #endregion

        #region Conversion Operators
        /// <include file="../Documentation~/Macaron.Reactor.xml" path="doc/members/member[@name='M:Macaron.Reactor.Cmd`2.op_Implicit(Macaron.Reactor.Transition{`0})~Macaron.Reactor.Cmd{`0,`1}']/*" />
        public static implicit operator Cmd<TState, TEffect>(Transition<TState> transition)
        {
            return new Cmd<TState, TEffect>(Cmd.StateTransitionTag, transition);
        }

        /// <include file="../Documentation~/Macaron.Reactor.xml" path="doc/members/member[@name='M:Macaron.Reactor.Cmd`2.op_Implicit(Macaron.Reactor.Transition{`0,`1})~Macaron.Reactor.Cmd{`0,`1}']/*" />
        public static implicit operator Cmd<TState, TEffect>(Transition<TState, TEffect> transition)
        {
            return new Cmd<TState, TEffect>(Cmd.EffectTransitionTag, transition);
        }

        /// <include file="../Documentation~/Macaron.Reactor.xml" path="doc/members/member[@name='M:Macaron.Reactor.Cmd`2.op_Implicit(Macaron.Reactor.AsyncOperation{`0})~Macaron.Reactor.Cmd{`0,`1}']/*" />
        public static implicit operator Cmd<TState, TEffect>(AsyncOperation<TState> asyncOperation)
        {
            return new Cmd<TState, TEffect>(Cmd.StateAsyncOperationTag, asyncOperation);
        }

        /// <include file="../Documentation~/Macaron.Reactor.xml" path="doc/members/member[@name='M:Macaron.Reactor.Cmd`2.op_Implicit(Macaron.Reactor.AsyncOperation{`0,`1})~Macaron.Reactor.Cmd{`0,`1}']/*" />
        public static implicit operator Cmd<TState, TEffect>(AsyncOperation<TState, TEffect> asyncOperation)
        {
            return new Cmd<TState, TEffect>(Cmd.EffectAsyncOperationTag, asyncOperation);
        }

        /// <include file="../Documentation~/Macaron.Reactor.xml" path="doc/members/member[@name='M:Macaron.Reactor.Cmd`2.op_Implicit(Macaron.Reactor.Cmd{`0})~Macaron.Reactor.Cmd{`0,`1}']/*" />
        public static implicit operator Cmd<TState, TEffect>(Cmd<TState> cmd)
        {
            return cmd.To<TEffect>();
        }
        #endregion

        #region Operator Overloading
        /// <include file="../Documentation~/Macaron.Reactor.xml" path="doc/members/member[@name='M:Macaron.Reactor.Cmd`2.op_Equality(Macaron.Reactor.Cmd{`0,`1},Macaron.Reactor.Cmd{`0,`1})']/*" />
        public static bool operator ==(Cmd<TState, TEffect> left, Cmd<TState, TEffect> right)
        {
            return left.Equals(right);
        }

        /// <include file="../Documentation~/Macaron.Reactor.xml" path="doc/members/member[@name='M:Macaron.Reactor.Cmd`2.op_Inequality(Macaron.Reactor.Cmd{`0,`1},Macaron.Reactor.Cmd{`0,`1})']/*" />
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

        /// <include file="../Documentation~/Macaron.Reactor.xml" path="doc/members/member[@name='P:Macaron.Reactor.Cmd`2.IsNone']/*" />
        public bool IsNone => _fn is null;

        /// <include file="../Documentation~/Macaron.Reactor.xml" path="doc/members/member[@name='P:Macaron.Reactor.Cmd`2.IsSync']/*" />
        public bool IsSync => _tag
            is Cmd.StateTransitionTag or Cmd.EffectTransitionTag;

        /// <include file="../Documentation~/Macaron.Reactor.xml" path="doc/members/member[@name='P:Macaron.Reactor.Cmd`2.IsAsync']/*" />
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
        /// <include file="../Documentation~/Macaron.Reactor.xml" path="doc/members/member[@name='M:Macaron.Reactor.Cmd`2.Equals(System.Object)']/*" />
        [BurstDiscard]
        public override bool Equals(object? obj)
        {
            return obj is Cmd<TState, TEffect> other && Equals(other);
        }

        /// <include file="../Documentation~/Macaron.Reactor.xml" path="doc/members/member[@name='M:Macaron.Reactor.Cmd`2.GetHashCode']/*" />
        [BurstDiscard]
        public override int GetHashCode()
        {
            return _fn != null ? _fn.GetHashCode() : 0;
        }
        #endregion

        #region IEquatable<Cmd<TState, TEffect>> Members
        /// <include file="../Documentation~/Macaron.Reactor.xml" path="doc/members/member[@name='M:Macaron.Reactor.Cmd`2.Equals(Macaron.Reactor.Cmd{`0,`1})']/*" />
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
