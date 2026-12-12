#nullable enable

using System;
using UnityEngine;

namespace Macaron.Reactor
{
    public static class Store
    {
        private static volatile Action<Exception> _unhandledExceptionHandler = Debug.LogException;

        public static Action<Exception> UnhandledExceptionHandler
        {
            get => _unhandledExceptionHandler;
            set => _unhandledExceptionHandler = value;
        }
    }
}
