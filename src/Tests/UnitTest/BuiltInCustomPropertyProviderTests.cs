// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System;
using System.Collections;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using WindowsRuntime.InteropServices;
using WindowsRuntime.InteropServices.Marshalling;

namespace UnitTest;

[TestClass]
public unsafe class BuiltInCustomPropertyProviderTests
{
    private static readonly Guid ProviderIid = new("7C925755-3E48-42B4-8677-76372267033F");
    private static readonly Guid TrackerTargetIid = new("64BD43F8-BFEE-4EC4-B7EB-2935158DAE21");
    private static readonly Guid PropertyValueIid = new("4BD682DD-7554-40E9-9A9B-82654EDE7E62");

    [TestMethod]
    public void UriSegments_ReturnNativeStringArray()
    {
        Uri uri = new("https://example.com/first/second");
        void* result = GetNativePropertyValue(uri, nameof(Uri.Segments));
        nint propertyValue = 0;
        void** strings = null;
        uint count = 0;

        try
        {
            Marshal.ThrowExceptionForHR(Marshal.QueryInterface((nint)result, in PropertyValueIid, out propertyValue));
            // Call 'IPropertyValue.GetStringArray'
            Marshal.ThrowExceptionForHR(((delegate* unmanaged[MemberFunction]<nint, uint*, void***, int>)(*(void***)propertyValue)[37])(propertyValue, &count, &strings));
            Assert.AreEqual((uint)uri.Segments.Length, count);

            for (int i = 0; i < count; i++)
            {
                Assert.AreEqual(uri.Segments[i], HStringMarshaller.ConvertToManaged(strings[i]));
            }
        }
        finally
        {
            for (int i = 0; i < count; i++)
            {
                HStringMarshaller.Free(strings[i]);
            }

            Marshal.FreeCoTaskMem((nint)strings);
            WindowsRuntimeMarshal.Free((void*)propertyValue);
            WindowsRuntimeMarshal.Free(result);
        }
    }

    [TestMethod]
    public void CollectionChangedProperties_ReturnNativeEnumAndBindableVectors()
    {
        NotifyCollectionChangedEventArgs args = new(NotifyCollectionChangedAction.Replace, new[] { "new", "second" }, new[] { "old", "previous" }, 3);
        void* result = GetNativePropertyValue(args, nameof(args.Action));
        nint propertyValue = 0;

        try
        {
            Marshal.ThrowExceptionForHR(Marshal.QueryInterface((nint)result, in PropertyValueIid, out propertyValue));
            int action;
            // Call 'IPropertyValue.GetInt32'
            Marshal.ThrowExceptionForHR(((delegate* unmanaged[MemberFunction]<nint, int*, int>)(*(void***)propertyValue)[11])(propertyValue, &action));
            Assert.AreEqual((int)NotifyCollectionChangedAction.Replace, action);
        }
        finally
        {
            WindowsRuntimeMarshal.Free((void*)propertyValue);
            WindowsRuntimeMarshal.Free(result);
        }

        CheckNativeItems(args, nameof(args.NewItems), args.NewItems);
        CheckNativeItems(args, nameof(args.OldItems), args.OldItems);
    }

    [TestMethod]
    public void ProviderSwitches_PreserveTrackerTargetsAndGateProperties()
    {
        bool enabled = !AppContext.TryGetSwitch("CSWINRT_ENABLE_DEFAULT_CUSTOM_PROPERTY_PROVIDER_SUPPORT", out bool configured) || configured;
        bool builtInEnabled = AppContext.TryGetSwitch("CSWINRT_ENABLE_BUILT_IN_MAPPED_TYPE_CUSTOM_PROPERTY_PROVIDER_SUPPORT", out bool builtInConfigured) && builtInConfigured;
        object[] targets =
        [
            new Uri("https://example.com/"),
            new PropertyChangedEventArgs("Value"),
            new DataErrorsChangedEventArgs("Value"),
            new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Reset)
        ];

        foreach (object target in targets)
        {
            void* ccw = WindowsRuntimeComWrappersMarshal.GetOrCreateComInterfaceForObject(target, CreateComInterfaceFlags.TrackerSupport);
            nint tracker = 0;
            nint provider = 0;
            void* name = null;
            void* property = null;

            try
            {
                Marshal.ThrowExceptionForHR(Marshal.QueryInterface((nint)ccw, in TrackerTargetIid, out tracker));
                Assert.AreEqual(enabled ? 0 : unchecked((int)0x80004002), Marshal.QueryInterface((nint)ccw, in ProviderIid, out provider));

                if (enabled)
                {
                    string propertyName = target switch
                    {
                        Uri => nameof(Uri.AbsoluteUri),
                        NotifyCollectionChangedEventArgs => nameof(NotifyCollectionChangedEventArgs.Action),
                        _ => "PropertyName"
                    };
                    name = HStringMarshaller.ConvertToUnmanaged(propertyName);

                    // Call 'ICustomPropertyProvider.GetCustomProperty' to distinguish CLR lookup from the type-only fallback
                    int hresult = ((delegate* unmanaged[MemberFunction]<nint, void*, void**, int>)(*(void***)provider)[6])(provider, name, &property);

                    Assert.AreEqual(builtInEnabled ? 0 : unchecked((int)0x80131515), hresult);
                    Assert.AreEqual(builtInEnabled, property is not null);
                }
            }
            finally
            {
                WindowsRuntimeMarshal.Free(property);
                HStringMarshaller.Free(name);
                WindowsRuntimeMarshal.Free((void*)provider);
                WindowsRuntimeMarshal.Free((void*)tracker);
                WindowsRuntimeMarshal.Free(ccw);
            }
        }
    }

    [TestMethod]
    public void UriProperties_ReturnClrValues()
    {
        Uri uri = new("https://user:pass@example.com:8443/path%20part?q=a%20b#frag");
        (string Name, Type Type, object Value)[] properties =
        [
            (nameof(Uri.AbsolutePath), typeof(string), uri.AbsolutePath),
            (nameof(Uri.AbsoluteUri), typeof(string), uri.AbsoluteUri),
            (nameof(Uri.LocalPath), typeof(string), uri.LocalPath),
            (nameof(Uri.Authority), typeof(string), uri.Authority),
            (nameof(Uri.HostNameType), typeof(UriHostNameType), uri.HostNameType),
            (nameof(Uri.IsDefaultPort), typeof(bool), uri.IsDefaultPort),
            (nameof(Uri.IsFile), typeof(bool), uri.IsFile),
            (nameof(Uri.IsLoopback), typeof(bool), uri.IsLoopback),
            (nameof(Uri.PathAndQuery), typeof(string), uri.PathAndQuery),
            (nameof(Uri.Segments), typeof(string[]), uri.Segments),
            (nameof(Uri.IsUnc), typeof(bool), uri.IsUnc),
            (nameof(Uri.Host), typeof(string), uri.Host),
            (nameof(Uri.Port), typeof(int), uri.Port),
            (nameof(Uri.Query), typeof(string), uri.Query),
            (nameof(Uri.Fragment), typeof(string), uri.Fragment),
            (nameof(Uri.Scheme), typeof(string), uri.Scheme),
            (nameof(Uri.OriginalString), typeof(string), uri.OriginalString),
            (nameof(Uri.DnsSafeHost), typeof(string), uri.DnsSafeHost),
            (nameof(Uri.IdnHost), typeof(string), uri.IdnHost),
            (nameof(Uri.IsAbsoluteUri), typeof(bool), uri.IsAbsoluteUri),
            (nameof(Uri.UserEscaped), typeof(bool), uri.UserEscaped),
            (nameof(Uri.UserInfo), typeof(string), uri.UserInfo)
        ];

        foreach (var property in properties)
        {
            CheckProperty(uri, property.Name, property.Type, property.Value);
        }
    }

    [TestMethod]
    public void EventArgsProperties_ReturnClrValues()
    {
        CheckProperty(new PropertyChangedEventArgs("Value"), "PropertyName", typeof(string), "Value");
        CheckProperty(new PropertyChangedEventArgs(null), "PropertyName", typeof(string), null);
        CheckProperty(new DataErrorsChangedEventArgs("Value"), "PropertyName", typeof(string), "Value");
        CheckProperty(new DataErrorsChangedEventArgs(null), "PropertyName", typeof(string), null);

        NotifyCollectionChangedEventArgs args = new(NotifyCollectionChangedAction.Add, "item", 3);

        CheckProperty(args, nameof(args.Action), typeof(NotifyCollectionChangedAction), args.Action);
        CheckProperty(args, nameof(args.NewItems), typeof(IList), args.NewItems);
        CheckProperty(args, nameof(args.OldItems), typeof(IList), null);
        CheckProperty(args, nameof(args.NewStartingIndex), typeof(int), 3);
        CheckProperty(args, nameof(args.OldStartingIndex), typeof(int), -1);
    }

    [TestMethod]
    public void UriProvider_UsesClrNamesAndStandardTypeMetadata()
    {
        Uri uri = new("https://example.com/a%20b");
        void* ccw = CreateProvider(uri);
        void* property = null;
        void* name = null;
        ABI.System.Type type = default;

        try
        {
            foreach (string unknownName in new[] { "", "RawUri", "SchemeName", "Path", "absoluteUri" })
            {
                property = GetProperty(ccw, unknownName);
                Assert.IsTrue(property is null, unknownName);
            }

            // Call 'ICustomPropertyProvider.get_Type'
            Marshal.ThrowExceptionForHR(((delegate* unmanaged[MemberFunction]<void*, ABI.System.Type*, int>)(*(void***)ccw)[9])(ccw, &type));
            Assert.AreEqual("Windows.Foundation.Uri", HStringMarshaller.ConvertToManaged(type.Name));
            Assert.AreEqual(Windows.UI.Xaml.Interop.TypeKind.Metadata, type.Kind);

            name = HStringMarshaller.ConvertToUnmanaged("AbsoluteUri");
            // Call 'ICustomPropertyProvider.GetIndexedProperty'
            Marshal.ThrowExceptionForHR(((delegate* unmanaged[MemberFunction]<void*, void*, ABI.System.Type, void**, int>)(*(void***)ccw)[7])(ccw, name, default, &property));
            Assert.IsTrue(property is null);
        }
        finally
        {
            ABI.System.TypeMarshaller.Dispose(type);
            HStringMarshaller.Free(name);
            WindowsRuntimeMarshal.Free(property);
            WindowsRuntimeMarshal.Free(ccw);
        }
    }

    [TestMethod]
    public void PropertyDescriptor_RoundTripsThroughProjectedInterface()
    {
        Uri uri = new("https://example.com/image.png");
        void* provider = CreateProvider(uri);
        void* property = null;
        void* roundTrip = null;
        nint originalUnknown = 0;
        nint roundTripUnknown = 0;
        Guid propertyIid = new("30DA92C0-23E8-42A0-AE7C-734A0E5D2782");
        Guid unknownIid = new("00000000-0000-0000-C000-000000000046");

        try
        {
            property = GetProperty(provider, nameof(Uri.AbsoluteUri));
            Microsoft.UI.Xaml.Data.ICustomProperty descriptor = ConvertPropertyToManaged(null, property);

            Assert.AreEqual(nameof(Uri.AbsoluteUri), descriptor.Name);
            Assert.AreEqual(typeof(string), descriptor.Type);
            Assert.IsTrue(descriptor.CanRead);
            Assert.IsFalse(descriptor.CanWrite);
            Assert.AreEqual(uri.AbsoluteUri, descriptor.GetValue(uri));
            Assert.ThrowsExactly<NotSupportedException>(() => descriptor.SetValue(uri, "changed"));
            Assert.ThrowsExactly<NotSupportedException>(() => descriptor.GetIndexedValue(uri, 0));
            Assert.ThrowsExactly<NotSupportedException>(() => descriptor.SetIndexedValue(uri, "changed", 0));
            Assert.AreSame(descriptor, ConvertPropertyToManaged(null, property));
            Assert.AreSame(descriptor, WindowsRuntimeObjectMarshaller.ConvertToManaged(property));
            Assert.AreSame(descriptor, WindowsRuntimeMarshal.ConvertToManaged(property));

            roundTrip = WindowsRuntimeMarshal.ConvertToUnmanaged(descriptor, in propertyIid);
            Marshal.ThrowExceptionForHR(Marshal.QueryInterface((nint)property, in unknownIid, out originalUnknown));
            Marshal.ThrowExceptionForHR(Marshal.QueryInterface((nint)roundTrip, in unknownIid, out roundTripUnknown));
            Assert.AreEqual(originalUnknown, roundTripUnknown);
        }
        finally
        {
            WindowsRuntimeMarshal.Free((void*)roundTripUnknown);
            WindowsRuntimeMarshal.Free((void*)originalUnknown);
            WindowsRuntimeMarshal.Free(roundTrip);
            WindowsRuntimeMarshal.Free(property);
            WindowsRuntimeMarshal.Free(provider);
        }
    }

    [TestMethod]
    public void PropertyDescriptor_ReportsProjectionModeRuntimeClassName()
    {
        bool useWux = AppContext.TryGetSwitch("CSWINRT_USE_WINDOWS_UI_XAML_PROJECTIONS", out bool enabled) && enabled;
        string expected = useWux ? "Windows.UI.Xaml.Data.ICustomProperty" : "Microsoft.UI.Xaml.Data.ICustomProperty";
        Guid inspectableIid = new("AF86E2E0-B12D-4C6A-9C5A-D7AA65101E90");
        void* provider = CreateProvider(new Uri("https://example.com/"));
        void* property = null;
        nint inspectable = 0;

        try
        {
            property = GetProperty(provider, nameof(Uri.AbsoluteUri));
            Assert.IsTrue(property is not null);
            Marshal.ThrowExceptionForHR(Marshal.QueryInterface((nint)property, in inspectableIid, out inspectable));

            foreach (nint pointer in new[] { (nint)property, inspectable })
            {
                void* name = null;

                try
                {
                    // Call 'IInspectable.GetRuntimeClassName'
                    Marshal.ThrowExceptionForHR(((delegate* unmanaged[MemberFunction]<nint, void**, int>)(*(void***)pointer)[4])(pointer, &name));
                    Assert.AreEqual(expected, HStringMarshaller.ConvertToManaged(name));
                }
                finally
                {
                    HStringMarshaller.Free(name);
                }
            }
        }
        finally
        {
            WindowsRuntimeMarshal.Free((void*)inspectable);
            WindowsRuntimeMarshal.Free(property);
            WindowsRuntimeMarshal.Free(provider);
        }
    }

    [TestMethod]
    public void UriDescriptor_IsReadOnlyAndPreservesGetterErrors()
    {
        Uri uri = new("https://example.com/");
        void* provider = CreateProvider(uri);
        void* property = GetProperty(provider, "AbsoluteUri");
        void* result = (void*)1;
        void* relative = WindowsRuntimeComWrappersMarshal.GetOrCreateComInterfaceForObject(new Uri("relative", UriKind.Relative), CreateComInterfaceFlags.TrackerSupport);

        try
        {
            byte canRead;
            byte canWrite;
            // Call 'ICustomProperty.get_CanRead'
            Marshal.ThrowExceptionForHR(((delegate* unmanaged[MemberFunction]<void*, byte*, int>)(*(void***)property)[13])(property, &canRead));
            // Call 'ICustomProperty.get_CanWrite'
            Marshal.ThrowExceptionForHR(((delegate* unmanaged[MemberFunction]<void*, byte*, int>)(*(void***)property)[12])(property, &canWrite));
            Assert.AreEqual((byte)1, canRead);
            Assert.AreEqual((byte)0, canWrite);

            // Call 'ICustomProperty.SetValue'
            int hresult = ((delegate* unmanaged[MemberFunction]<void*, void*, void*, int>)(*(void***)property)[9])(property, provider, null);
            Assert.AreEqual(unchecked((int)0x80131515), hresult);

            // Call 'ICustomProperty.GetIndexedValue'
            hresult = ((delegate* unmanaged[MemberFunction]<void*, void*, void*, void**, int>)(*(void***)property)[10])(property, provider, null, &result);
            Assert.AreEqual(unchecked((int)0x80131515), hresult);
            Assert.IsTrue(result is null);

            // Call 'ICustomProperty.SetIndexedValue'
            hresult = ((delegate* unmanaged[MemberFunction]<void*, void*, void*, void*, int>)(*(void***)property)[11])(property, provider, null, null);
            Assert.AreEqual(unchecked((int)0x80131515), hresult);

            // Call 'ICustomProperty.GetValue' with a relative Uri to exercise the CLR getter failure
            hresult = ((delegate* unmanaged[MemberFunction]<void*, void*, void**, int>)(*(void***)property)[8])(property, relative, &result);
            Assert.AreEqual(unchecked((int)0x80131509), hresult);
            Assert.IsTrue(result is null);
        }
        finally
        {
            WindowsRuntimeMarshal.Free(relative);
            WindowsRuntimeMarshal.Free(property);
            WindowsRuntimeMarshal.Free(provider);
        }
    }

    private static void CheckNativeItems(object target, string name, IList expected)
    {
        void* result = GetNativePropertyValue(target, name);
        nint vector = 0;
        Guid vectorIid = WindowsRuntimeMarshal.GetIid<IList>();

        try
        {
            Marshal.ThrowExceptionForHR(Marshal.QueryInterface((nint)result, in vectorIid, out vector));
            uint size;
            // Call 'IBindableVector.get_Size'
            Marshal.ThrowExceptionForHR(((delegate* unmanaged[MemberFunction]<nint, uint*, int>)(*(void***)vector)[7])(vector, &size));
            Assert.AreEqual((uint)expected.Count, size);

            for (uint i = 0; i < size; i++)
            {
                void* item = null;
                nint propertyValue = 0;
                void* text = null;

                try
                {
                    // Call 'IBindableVector.GetAt'
                    Marshal.ThrowExceptionForHR(((delegate* unmanaged[MemberFunction]<nint, uint, void**, int>)(*(void***)vector)[6])(vector, i, &item));
                    Marshal.ThrowExceptionForHR(Marshal.QueryInterface((nint)item, in PropertyValueIid, out propertyValue));
                    // Call 'IPropertyValue.GetString'
                    Marshal.ThrowExceptionForHR(((delegate* unmanaged[MemberFunction]<nint, void**, int>)(*(void***)propertyValue)[19])(propertyValue, &text));
                    Assert.AreEqual(expected[(int)i], HStringMarshaller.ConvertToManaged(text));
                }
                finally
                {
                    HStringMarshaller.Free(text);
                    WindowsRuntimeMarshal.Free((void*)propertyValue);
                    WindowsRuntimeMarshal.Free(item);
                }
            }
        }
        finally
        {
            WindowsRuntimeMarshal.Free((void*)vector);
            WindowsRuntimeMarshal.Free(result);
        }
    }

    private static void* GetNativePropertyValue(object target, string name)
    {
        void* provider = CreateProvider(target);
        void* property = null;
        void* result = null;

        try
        {
            property = GetProperty(provider, name);
            Assert.IsTrue(property is not null, name);
            // Call 'ICustomProperty.GetValue'
            Marshal.ThrowExceptionForHR(((delegate* unmanaged[MemberFunction]<void*, void*, void**, int>)(*(void***)property)[8])(property, provider, &result));
            return result;
        }
        finally
        {
            WindowsRuntimeMarshal.Free(property);
            WindowsRuntimeMarshal.Free(provider);
        }
    }

    private static void CheckProperty(object target, string name, Type expectedType, object expected)
    {
        void* provider = CreateProvider(target);
        void* property = null;
        void* result = null;
        void* propertyName = null;
        ABI.System.Type type = default;

        try
        {
            property = GetProperty(provider, name);
            Assert.IsTrue(property is not null, name);
            // Call 'ICustomProperty.get_Name'
            Marshal.ThrowExceptionForHR(((delegate* unmanaged[MemberFunction]<void*, void**, int>)(*(void***)property)[7])(property, &propertyName));
            Assert.AreEqual(name, HStringMarshaller.ConvertToManaged(propertyName));

            // Call 'ICustomProperty.get_Type'
            Marshal.ThrowExceptionForHR(((delegate* unmanaged[MemberFunction]<void*, ABI.System.Type*, int>)(*(void***)property)[6])(property, &type));
            Assert.AreEqual(expectedType, ABI.System.TypeMarshaller.ConvertToManaged(type));

            // Call 'ICustomProperty.GetValue'
            Marshal.ThrowExceptionForHR(((delegate* unmanaged[MemberFunction]<void*, void*, void**, int>)(*(void***)property)[8])(property, provider, &result));
            object actual = WindowsRuntimeObjectMarshaller.ConvertToManaged(result);

            if (expected is IList list)
            {
                CollectionAssert.AreEqual(list, (IList)actual);
            }
            else
            {
                Assert.AreEqual(expected, actual, name);
            }
        }
        finally
        {
            ABI.System.TypeMarshaller.Dispose(type);
            HStringMarshaller.Free(propertyName);
            WindowsRuntimeMarshal.Free(result);
            WindowsRuntimeMarshal.Free(property);
            WindowsRuntimeMarshal.Free(provider);
        }
    }

    private static void* CreateProvider(object target)
    {
        void* ccw = WindowsRuntimeComWrappersMarshal.GetOrCreateComInterfaceForObject(target, CreateComInterfaceFlags.TrackerSupport);

        try
        {
            Marshal.ThrowExceptionForHR(Marshal.QueryInterface((nint)ccw, in ProviderIid, out nint provider));
            return (void*)provider;
        }
        finally
        {
            WindowsRuntimeMarshal.Free(ccw);
        }
    }

    private static void* GetProperty(void* provider, string name)
    {
        void* hstring = HStringMarshaller.ConvertToUnmanaged(name);
        void* property = null;

        try
        {
            // Call 'ICustomPropertyProvider.GetCustomProperty'
            Marshal.ThrowExceptionForHR(((delegate* unmanaged[MemberFunction]<void*, void*, void**, int>)(*(void***)provider)[6])(provider, hstring, &property));
            return property;
        }
        finally
        {
            HStringMarshaller.Free(hstring);
        }
    }

    [UnsafeAccessor(UnsafeAccessorKind.StaticMethod, Name = "ConvertToManaged")]
    private static extern Microsoft.UI.Xaml.Data.ICustomProperty ConvertPropertyToManaged(
        [UnsafeAccessorType("ABI.Microsoft.UI.Xaml.Data.ICustomPropertyMarshaller, WinRT.Projection")] object unused,
        void* value);
}
