// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Windows.Foundation;
using WindowsRuntime.InteropServices.Marshalling;
using static System.Runtime.InteropServices.ComWrappers;

namespace WindowsRuntime.InteropServices;

/// <summary>
/// The <c>IInspectable</c> implementation for managed types.
/// </summary>
/// <see href="https://learn.microsoft.com/windows/win32/api/inspectable/nn-inspectable-iinspectable"/>
[WindowsRuntimeImplementationOnlyMember]
public static unsafe class IInspectableImpl
{
    /// <summary>
    /// The <see cref="IInspectableVftbl"/> value for the managed <c>IInspectable</c> implementation.
    /// </summary>
    [FixedAddressValueType]
    private static readonly IInspectableVftbl Vftbl;

    /// <summary>
    /// Initializes <see cref="Vftbl"/>.
    /// </summary>
    static IInspectableImpl()
    {
        *(IUnknownVftbl*)Unsafe.AsPointer(ref Vftbl) = *(IUnknownVftbl*)IUnknownImpl.Vtable;

        Vftbl.GetIids = &GetIids;
        Vftbl.GetRuntimeClassName = &GetRuntimeClassName;
        Vftbl.GetTrustLevel = &GetTrustLevel;
    }

    /// <summary>
    /// Gets a pointer to the managed <c>IInspectable</c> implementation.
    /// </summary>
    public static nint Vtable
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => (nint)Unsafe.AsPointer(in Vftbl);
    }

    /// <see href="https://learn.microsoft.com/windows/win32/api/inspectable/nf-inspectable-iinspectable-getiids"/>
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvMemberFunction)])]
    private static HRESULT GetIids(void* thisPtr, uint* iidCount, Guid** iids)
    {
        if (iidCount is null || iids is null)
        {
            return WellKnownErrorCodes.E_POINTER;
        }

        try
        {
            object instance = ComInterfaceDispatch.GetInstance<object>((ComInterfaceDispatch*)thisPtr);

            // Get the marshalling info for the current object. Note that we don't necessary have an exact match.
            // For instance, consider the scenario where 'typeof(Foo)' has been marshalled as 'object' to native.
            // The CCW would be for a concrete 'RuntimeType' instance, which we can't know about. This logic
            // takes care of finding the best marshalling info match for similar cases (e.g. for 'Exception' too).
            if (!WindowsRuntimeMarshallingInfo.TryGetInfo(instance.GetType(), out WindowsRuntimeMarshallingInfo? marshallingInfo))
            {
                marshallingInfo = WindowsRuntimeMarshallingInfo.GetOpaqueInfo(instance);
            }

            // Get the managed CCW vtable entries to gather the IIDs. This method should only be used with
            // managed objects that were produced by 'WindowsRuntimeComWrappers', so this should never fail.
            WindowsRuntimeVtableInfo vtableInfo = marshallingInfo.GetVtableInfo();

            Guid* pIids = (Guid*)Marshal.AllocCoTaskMem(sizeof(Guid) * vtableInfo.Count);

            // Copy the IIDs manually, as we need to select from 'ComInterfaceEntry' to just 'Guid'
            for (int i = 0; i < vtableInfo.Count; i++)
            {
                pIids[i] = vtableInfo.VtableEntries[i].IID;
            }

            *iidCount = (uint)vtableInfo.Count;
            *iids = pIids;

            return WellKnownErrorCodes.S_OK;
        }
        catch (Exception e)
        {
            return RestrictedErrorInfoExceptionMarshaller.ConvertToUnmanaged(e);
        }
    }

    /// <see href="https://learn.microsoft.com/windows/win32/api/inspectable/nf-inspectable-iinspectable-getruntimeclassname"/>
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvMemberFunction)])]
    private static HRESULT GetRuntimeClassName(void* thisPtr, HSTRING* className)
    {
        if (className is null)
        {
            return WellKnownErrorCodes.E_POINTER;
        }

        try
        {
            object instance = ComInterfaceDispatch.GetInstance<object>((ComInterfaceDispatch*)thisPtr);

            // Get the marshalling info for the current object (see additional notes above)
            if (!WindowsRuntimeMarshallingInfo.TryGetInfo(instance.GetType(), out WindowsRuntimeMarshallingInfo? marshallingInfo))
            {
                marshallingInfo = WindowsRuntimeMarshallingInfo.GetOpaqueInfo(instance);
            }

            // Like for 'GetIids', this method should only be called on managed types, and it should never fail
            string runtimeClassName = marshallingInfo.GetRuntimeClassName();

            *className = HStringMarshaller.ConvertToUnmanaged(runtimeClassName);

            return WellKnownErrorCodes.S_OK;
        }
        catch (Exception e)
        {
            return RestrictedErrorInfoExceptionMarshaller.ConvertToUnmanaged(e);
        }
    }

    /// <see href="https://learn.microsoft.com/windows/win32/api/inspectable/nf-inspectable-iinspectable-gettrustlevel"/>
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvMemberFunction)])]
    private static HRESULT GetTrustLevel(void* thisPtr, TrustLevel* trustLevel)
    {
        if (trustLevel is null)
        {
            return WellKnownErrorCodes.E_POINTER;
        }

        *trustLevel = TrustLevel.BaseTrust;

        return WellKnownErrorCodes.S_OK;
    }
}
