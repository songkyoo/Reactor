#nullable enable

namespace Macaron.Reactor
{
    partial class Store<TState, TIntent, TEffect>
    {
        private readonly struct DispatchItem
        {
            #region Conversion Operators
            public static implicit operator DispatchItem(TIntent intent) => new(intent);

            public static implicit operator DispatchItem(Cmd<TState, TEffect> cmd) => new(cmd);

            public static explicit operator TIntent(DispatchItem dispatchItem)
            {
                return dispatchItem._intent!;
            }

            public static explicit operator Cmd<TState, TEffect>(DispatchItem dispatchItem)
            {
                return dispatchItem._cmd;
            }
            #endregion

            #region Fields
            private readonly int _tag;
            private readonly TIntent? _intent;
            private readonly Cmd<TState, TEffect> _cmd;
            #endregion

            #region Properties
            public bool IsIntent => _tag is 1;

            public bool IsIntentOrSyncCmd => _tag is 1 || (_tag is 2 && _cmd.IsSync);

            public bool IsCmd => _tag is 2;
            #endregion

            #region Constructors
            private DispatchItem(TIntent intent)
            {
                _tag = 1;
                _intent = intent;
                _cmd = default;
            }

            private DispatchItem(Cmd<TState, TEffect> cmd)
            {
                _tag = 2;
                _intent = default;
                _cmd = cmd;
            }
            #endregion
        }
    }
}
