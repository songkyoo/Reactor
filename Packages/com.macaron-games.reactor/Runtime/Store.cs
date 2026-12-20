#nullable enable

using System;
using System.Runtime.ExceptionServices;

namespace Macaron.Reactor
{
    /// <include file="../Documentation~/Macaron.Reactor.xml" path="doc/members/member[@name='T:Macaron.Reactor.Store']/*" />
    public static class Store
    {
        private static volatile Action<Exception>? _unhandledExceptionHandler;

        /// <include file="../Documentation~/Macaron.Reactor.xml" path="doc/members/member[@name='P:Macaron.Reactor.Store.UnhandledExceptionHandler']/*" />
        public static Action<Exception>? UnhandledExceptionHandler
        {
            get => _unhandledExceptionHandler;
            set => _unhandledExceptionHandler = value;
        }

        internal static void ReportUnhandledException(Exception exception)
        {
            if (UnhandledExceptionHandler is { } handler)
            {
                handler(exception);

                return;
            }

            ExceptionDispatchInfo.Capture(exception).Throw();
        }
    }
}
