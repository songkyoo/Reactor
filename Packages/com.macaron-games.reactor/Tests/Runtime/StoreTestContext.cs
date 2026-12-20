#nullable enable

using System;
using System.Collections.Generic;
using System.Threading;

namespace Macaron.Reactor.Tests
{
    internal static class StoreTestContext
    {
        internal static void DispatchWithoutSynchronizationContext(IStore<int, int> store, int intent)
        {
            // 워커에서 완료 처리가 시작되도록 ValueTask가 Unity 컨텍스트를 캡처하지 않게 한다.
            var context = SynchronizationContext.Current;

            try
            {
                SynchronizationContext.SetSynchronizationContext(null);
                store.Dispatch(intent);
            }
            finally
            {
                SynchronizationContext.SetSynchronizationContext(context);
            }
        }

        internal static List<Exception> CaptureGlobalReports(Action action)
        {
            var reported = new List<Exception>();
            var previousHandler = Store.UnhandledExceptionHandler;

            Store.UnhandledExceptionHandler = reported.Add;

            try
            {
                action();
            }
            finally
            {
                Store.UnhandledExceptionHandler = previousHandler;
            }

            return reported;
        }
    }
}
