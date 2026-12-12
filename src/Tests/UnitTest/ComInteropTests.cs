using System;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Windows.ApplicationModel.DataTransfer;
using Windows.ApplicationModel.DataTransfer.DragDrop.Core;
using Windows.Foundation;
using Windows.Graphics.Display;
using Windows.Graphics.Printing;
using Windows.Media;
using Windows.Media.PlayTo;
using Windows.Security.Authentication.Web.Core;
using Windows.Security.Credentials;
using Windows.Security.Credentials.UI;
using Windows.UI.ApplicationSettings;
using Windows.UI.Input;
using Windows.UI.Input.Core;
using Windows.UI.Input.Spatial;
using Windows.UI.ViewManagement;
using TestComponentCSharp;
using WindowsRuntime.InteropServices;
using WindowsRuntime.InteropServices.Marshalling;

namespace UnitTest
{
    [GeneratedComInterface]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    [Guid("15651B9F-6C6B-4CC0-944C-C7D7B0F36F81")]
    internal partial interface IComInterop
    {
        Int64 ReturnWindowHandle(IntPtr hwnd, Guid iid);
    }

    // Note: Many of the COM interop APIs cannot be easily tested without significant test setup.
    // These cases either expect a runtime exception, or are compile-time only (skipped to validate types).
    [TestClass]
    public class ComInteropTests
    {
        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public unsafe void TestIStringableCCW(bool withAdditionalInterface)
        {
            IStringable instance = withAdditionalInterface ? new StringableAndDisposable() : new StringableOnly();

            using WindowsRuntimeObjectReferenceValue ccw = WindowsRuntimeInterfaceMarshaller<IStringable>.ConvertToUnmanaged(
                instance, typeof(IStringable).GUID);

            void* thisPtr = ccw.GetThisPtrUnsafe();
            void* result = null;

            Assert.AreNotEqual(IntPtr.Zero, (IntPtr)thisPtr);

            try
            {
                Marshal.ThrowExceptionForHR(((delegate* unmanaged[MemberFunction]<void*, void**, int>)(*(void***)thisPtr)[6])(thisPtr, &result));

                Assert.AreEqual("server test", HStringMarshaller.ConvertToManaged(result));
            }
            finally
            {
                HStringMarshaller.Free(result);
            }
        }

        [TestMethod]
        public unsafe void IInspectableExports_ValidateOutputPointers()
        {
            using WindowsRuntimeObjectReferenceValue ccw = WindowsRuntimeInterfaceMarshaller<IStringable>.ConvertToUnmanaged(
                new StringableOnly(), typeof(IStringable).GUID);
            void* thisPtr = ccw.GetThisPtrUnsafe();
            void** vtable = (void**)IInspectableImpl.Vtable;
            var getIids = (delegate* unmanaged[MemberFunction]<void*, uint*, Guid**, int>)vtable[3];
            var getClassName = (delegate* unmanaged[MemberFunction]<void*, void**, int>)vtable[4];
            var getTrustLevel = (delegate* unmanaged[MemberFunction]<void*, int*, int>)vtable[5];
            uint count = 0;
            Guid* iids = null;
            void* className = null;
            int trustLevel = -1;
            const int E_POINTER = unchecked((int)0x80004003);
            try
            {
                Assert.AreEqual(E_POINTER, getIids(thisPtr, null, &iids));
                Assert.AreEqual(E_POINTER, getIids(thisPtr, &count, null));
                Assert.AreEqual(E_POINTER, getClassName(thisPtr, null));
                Assert.AreEqual(E_POINTER, getTrustLevel(thisPtr, null));

                Assert.AreEqual(0, getIids(thisPtr, &count, &iids));
                Assert.IsGreaterThan(0u, count);
                Assert.AreNotEqual(IntPtr.Zero, (IntPtr)iids);
                Assert.AreEqual(0, getClassName(thisPtr, &className));
                Assert.AreEqual(0, getTrustLevel(thisPtr, &trustLevel));
                Assert.AreEqual(0, trustLevel);
            }
            finally
            {
                Marshal.FreeCoTaskMem((IntPtr)iids);
                HStringMarshaller.Free(className);
            }
        }

        [TestMethod]
        public unsafe void DefaultRuntimeExports_NullOutputPointers_ReturnEPointer()
        {
            using WindowsRuntimeObjectReferenceValue ccw = WindowsRuntimeInterfaceMarshaller<IStringable>.ConvertToUnmanaged(
                new StringableOnly(), typeof(IStringable).GUID);
            void* thisPtr = ccw.GetThisPtrUnsafe();
            void** stringable = (void**)IStringableImpl.Vtable;
            void** weakReferenceSource = (void**)IWeakReferenceSourceImpl.Vtable;
            void** provider = (void**)ICustomPropertyProviderImpl.Vtable;
            ABI.System.Type type = ABI.System.TypeMarshaller.ConvertToUnmanaged(typeof(int));
            const int E_POINTER = unchecked((int)0x80004003);
            try
            {
                Assert.AreEqual(E_POINTER, ((delegate* unmanaged[MemberFunction]<void*, void**, int>)stringable[6])(thisPtr, null));
                Assert.AreEqual(E_POINTER, ((delegate* unmanaged[MemberFunction]<void*, void**, int>)weakReferenceSource[3])(thisPtr, null));
                Assert.AreEqual(E_POINTER, ((delegate* unmanaged[MemberFunction]<void*, void*, void**, int>)provider[6])(thisPtr, null, null));
                Assert.AreEqual(E_POINTER, ((delegate* unmanaged[MemberFunction]<void*, void*, ABI.System.Type, void**, int>)provider[7])(thisPtr, null, type, null));
                Assert.AreEqual(E_POINTER, ((delegate* unmanaged[MemberFunction]<void*, void**, int>)provider[8])(thisPtr, null));
                Assert.AreEqual(E_POINTER, ((delegate* unmanaged[MemberFunction]<void*, ABI.System.Type*, int>)provider[9])(thisPtr, null));
            }
            finally
            {
                ABI.System.TypeMarshaller.Dispose(type);
            }
        }

        [TestMethod]
        public unsafe void ProjectedEventAdd_NullToken_ReturnsEPointer()
        {
            ManagedSingleton target = new();
            EventHandler<int> handler = (_, _) => { };
            using WindowsRuntimeObjectReferenceValue ccw = WindowsRuntimeInterfaceMarshaller<ISingleton>.ConvertToUnmanaged(
                target, WindowsRuntimeMarshal.GetIid<ISingleton>());
            using WindowsRuntimeObjectReferenceValue nativeHandler = WindowsRuntimeDelegateMarshaller.ConvertToUnmanaged(
                handler, WindowsRuntimeMarshal.GetIid<EventHandler<int>>());
            void* thisPtr = ccw.GetThisPtrUnsafe();
            void** vtable = *(void***)thisPtr;
            var add = (delegate* unmanaged[MemberFunction]<void*, void*, long*, int>)vtable[8];
            var remove = (delegate* unmanaged[MemberFunction]<void*, long, int>)vtable[9];
            long token = 0;

            Assert.AreEqual(unchecked((int)0x80004003), add(thisPtr, nativeHandler.GetThisPtrUnsafe(), null));
            Assert.AreEqual(0, add(thisPtr, nativeHandler.GetThisPtrUnsafe(), &token));
            Assert.IsTrue(target.HasHandlers);
            Assert.AreEqual(0, remove(thisPtr, token));
            Assert.IsFalse(target.HasHandlers);
        }

        private sealed class ManagedSingleton : ISingleton
        {
            public int IntProperty { get; set; }
            public event EventHandler<int> IntPropertyChanged;
            public bool HasHandlers => IntPropertyChanged is not null;
        }

        private sealed class StringableOnly : IStringable
        {
            public override string ToString() => "server test";
        }

        private sealed class StringableAndDisposable : IStringable, IDisposable
        {
            public override string ToString() => "server test";

            public void Dispose() { }
        }

        [TestMethod]
        public void TestHWND()
        {
            var comInterop = (IComInterop)Class.ComInterop;
            if (Environment.Is64BitProcess)
            {
                var hwnd = new IntPtr(0x0123456789ABCDEF);
                var value = comInterop.ReturnWindowHandle(hwnd, typeof(IComInterop).GUID);
                var hwndValue = hwnd.ToInt64();
                Assert.AreEqual(hwndValue, value);
            }
            else
            {
                var hwnd = new IntPtr(0x01234567);
                var value = comInterop.ReturnWindowHandle(hwnd, typeof(IComInterop).GUID);
                var hwndValue = hwnd.ToInt32();
                Assert.AreEqual(hwndValue, value);
            }
        }

        [TestMethod]
        public void TestAccountsSettingsPane()
        {
            Assert.ThrowsExactly<COMException>(() => AccountsSettingsPane.GetForWindow(new IntPtr(0)));
            Assert.ThrowsExactly<COMException>(() => AccountsSettingsPane.ShowAddAccountForWindowAsync(new IntPtr(0)));
            Assert.ThrowsExactly<COMException>(() => AccountsSettingsPane.ShowManageAccountsForWindowAsync(new IntPtr(0)));
        }

        [TestMethod]
        public void TestDragDropManager()
        {
            Assert.ThrowsExactly<COMException>(() => CoreDragDropManager.GetForWindow(new IntPtr(0)));
        }

        [TestMethod]
        public void TestInputPane()
        {
            Assert.ThrowsExactly<TypeInitializationException>(() => InputPane.GetForWindow(new IntPtr(0)));
        }

        [TestMethod]
        public void TestPlayToManager()
        {
            // 'PlayToManager' is deprecated in the Windows SDK, so it is projected with '[Obsolete]'. This
            // test covers its interop extensions regardless, so suppress 'CS0618' to keep the intentional
            // usage from breaking the build (warnings are treated as errors).
#pragma warning disable CS0618
            Assert.ThrowsExactly<COMException>(() => PlayToManager.GetForWindow(new IntPtr(0)));
            PlayToManager.ShowPlayToUIForWindow(new IntPtr(0));
#pragma warning restore CS0618
        }

        [TestMethod]
        public void TestPrintManager()
        {
            Assert.ThrowsExactly<COMException>(() => PrintManager.GetForWindow(new IntPtr(0)));
            Assert.ThrowsExactly<COMException>(() => PrintManager.ShowPrintUIForWindowAsync(new IntPtr(0)));
        }

        [TestMethod]
        public void TestRadialControllerConfiguration()
        {
            Assert.ThrowsExactly<COMException>(() => RadialControllerConfiguration.GetForWindow(new IntPtr(0)));
        }

        // Skipping this test as it causes a hang
        [TestMethod]
        [Ignore("Compile-time only interop test")]
        public void TestRadialControllerIndependentInputSource()
        {
            var radialControllerIndependentInputSource =
                RadialControllerIndependentInputSource.CreateForWindow(new IntPtr(0));

            Assert.IsInstanceOfType<Windows.UI.Input.Core.RadialControllerIndependentInputSource>(
                radialControllerIndependentInputSource);
        }

        // Skipping this test as it causes a hang
        [TestMethod]
        [Ignore("Compile-time only interop test")]
        public void TestRadialControllerInterop()
        {
            var radialController = RadialController.CreateForWindow(new IntPtr(0));
            Assert.IsInstanceOfType<Windows.UI.Input.RadialController>(radialController);
        }

        // Skipping this test as it raises non-catchable 'System.AccessViolationException' occurred in Windows.dll
        [TestMethod]
        [Ignore("Compile-time only interop test")]
        public void TestSpatialInteractionManager()
        {
            Assert.ThrowsExactly<COMException>(() => SpatialInteractionManager.GetForWindow(new IntPtr(0)));
        }

        // Skipping this test as it raises non-catchable 'System.AccessViolationException' occurred in Windows.dll
        [TestMethod]
        [Ignore("Compile-time only interop test")]
        public void TestSystemMediaTransportControls()
        {
            Assert.ThrowsExactly<COMException>(() => SystemMediaTransportControls.GetForWindow(new IntPtr(0)));
        }

        [TestMethod]
        public void TestUIViewSettings()
        {
            Assert.ThrowsExactly<COMException>(() => UIViewSettings.GetForWindow(new IntPtr(0)));
        }

        [TestMethod]
        public void TestUserConsentVerifier()
        {
            var operation = UserConsentVerifier.RequestVerificationForWindowAsync(new IntPtr(0), "message");
            Assert.IsNotNull(operation);
        }

        [TestMethod]
        public void TestWebAuthenticationCoreManager()
        {
            WebAccountProvider provider = new WebAccountProvider("id", "name", null);
            WebTokenRequest webTokenRequest = new WebTokenRequest(provider);

            Assert.ThrowsExactly<ArgumentException>(() =>
                WebAuthenticationCoreManager.RequestTokenForWindowAsync(new IntPtr(0), webTokenRequest));

            var webAccount = new WebAccount(provider, "user name", 0);

            Assert.ThrowsExactly<ArgumentException>(() =>
                WebAuthenticationCoreManager.RequestTokenWithWebAccountForWindowAsync(
                    new IntPtr(0), webTokenRequest, webAccount));
        }

        // Skipping as API isn't available in pipeline yet.
        [TestMethod]
        [Ignore("Compile-time only interop test")]
        public void TestDisplayInformation()
        {
            Assert.ThrowsExactly<COMException>(() => DisplayInformation.GetForWindow(new IntPtr(0)));
            Assert.ThrowsExactly<COMException>(() => DisplayInformation.GetForMonitor(new IntPtr(0)));
        }

        [TestMethod]
        public void TestDataTransferManager()
        {
            Assert.ThrowsExactly<COMException>(() => DataTransferManager.GetForWindow(new IntPtr(0)));
            Assert.ThrowsExactly<COMException>(() => DataTransferManager.ShowShareUIForWindow(new IntPtr(0)));
        }
    }
}