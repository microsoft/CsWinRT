// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System;
using Windows.Foundation;
using WindowsRuntime.InteropServices;
using WindowsRuntime.InteropServices.Marshalling;

namespace UnitTest;

[TestClass]
public unsafe class AsyncHandlerCcwTests
{
    [TestMethod]
    public void Completed_NullBeforeAssignmentSucceedsButCannotClearAssignedHandler()
    {
        IAsyncOperation<int> operation = AsyncInfo.FromResult(42);
        AsyncOperationCompletedHandler<int> handler = (_, _) => { };
        using WindowsRuntimeObjectReferenceValue ccw = WindowsRuntimeInterfaceMarshaller<IAsyncOperation<int>>.ConvertToUnmanaged(
            operation, WindowsRuntimeMarshal.GetIid<IAsyncOperation<int>>());
        using WindowsRuntimeObjectReferenceValue nativeHandler = WindowsRuntimeDelegateMarshaller.ConvertToUnmanaged(
            handler, WindowsRuntimeMarshal.GetIid<AsyncOperationCompletedHandler<int>>());
        void* thisPtr = ccw.GetThisPtrUnsafe();
        var setCompleted = (delegate* unmanaged[MemberFunction]<void*, void*, int>)(*(void***)thisPtr)[6];
        try
        {
            Assert.AreEqual(0, setCompleted(thisPtr, null));
            Assert.IsNull(operation.Completed);
            Assert.AreEqual(0, setCompleted(thisPtr, nativeHandler.GetThisPtrUnsafe()));
            Assert.AreSame(handler, operation.Completed);

            InvalidOperationException error = Assert.ThrowsExactly<InvalidOperationException>(() => operation.Completed = null);
            Assert.AreEqual(error.HResult, setCompleted(thisPtr, null));
            Assert.AreSame(handler, operation.Completed);
        }
        finally
        {
            operation.Close();
            UnitTestHelper.RoClearError();
        }
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void Progress_CanClearAssignedHandler(bool withResult)
    {
        if (withResult)
        {
            IAsyncOperationWithProgress<int, int> operation = AsyncInfo.FromResultWithProgress<int, int>(42);
            AsyncOperationProgressHandler<int, int> handler = (_, _) => { };
            VerifyProgressClearing(operation, handler, () => operation.Progress);
        }
        else
        {
            IAsyncActionWithProgress<int> operation = AsyncInfo.CompletedActionWithProgress<int>();
            AsyncActionProgressHandler<int> handler = (_, _) => { };
            VerifyProgressClearing(operation, handler, () => operation.Progress);
        }
    }

    private static void VerifyProgressClearing<TAsync, THandler>(TAsync operation, THandler handler, Func<THandler> getHandler)
        where TAsync : class, IAsyncInfo
        where THandler : Delegate
    {
        using WindowsRuntimeObjectReferenceValue ccw = WindowsRuntimeInterfaceMarshaller<TAsync>.ConvertToUnmanaged(
            operation, WindowsRuntimeMarshal.GetIid<TAsync>());
        using WindowsRuntimeObjectReferenceValue nativeHandler = WindowsRuntimeDelegateMarshaller.ConvertToUnmanaged(
            handler, WindowsRuntimeMarshal.GetIid<THandler>());
        void* thisPtr = ccw.GetThisPtrUnsafe();
        var setProgress = (delegate* unmanaged[MemberFunction]<void*, void*, int>)(*(void***)thisPtr)[6];
        try
        {
            Assert.AreEqual(0, setProgress(thisPtr, nativeHandler.GetThisPtrUnsafe()));
            Assert.AreSame(handler, getHandler());
            Assert.AreEqual(0, setProgress(thisPtr, null));
            Assert.IsNull(getHandler());
        }
        finally
        {
            operation.Close();
        }
    }
}
