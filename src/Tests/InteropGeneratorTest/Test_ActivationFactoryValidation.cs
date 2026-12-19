// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace InteropGeneratorTest;

[TestClass]
public sealed unsafe class Test_ActivationFactoryValidation
{
    private const string ModuleType = "WindowsRuntime.InteropServices.WindowsRuntimeDllModule, WinRT.Runtime";

    [TestMethod]
    [DataRow(0)]
    [DataRow(1)]
    [DataRow(2)]
    [DataRow(3)]
    public void DllActivation_RejectsMissingFactoriesAndPreservesResults(int scenario)
    {
        delegate* unmanaged[Stdcall]<void*, void**, int> callback = scenario switch
        {
            0 => &SuccessWithoutOutput,
            1 => &SuccessWithNull,
            2 => &FailureWithoutOutput,
            _ => &SuccessWithFactory
        };
        object module = CreateModule("Unused.dll", 0, callback, null);
        void* factory = (void*)0x1234;
        int result = GetActivationFactory(module, "Contoso.Component", out factory);

        Assert.AreEqual(scenario switch
        {
            2 => unchecked((int)0x80070005),
            3 => 0,
            _ => unchecked((int)0x8000FFFF)
        }, result);
        Assert.AreEqual(scenario == 3 ? (nint)0x5678 : 0, (nint)factory);
    }

    [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
    [return: UnsafeAccessorType(ModuleType)]
    private static extern object CreateModule(
        string fileName,
        nint moduleHandle,
        delegate* unmanaged[Stdcall]<void*, void**, int> getActivationFactory,
        delegate* unmanaged[Stdcall]<int> canUnloadNow);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "GetActivationFactoryUnsafe")]
    private static extern int GetActivationFactory(
        [UnsafeAccessorType(ModuleType)] object module,
        string runtimeClassName,
        out void* factory);

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static int SuccessWithoutOutput(void* name, void** factory) => 0;

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static int SuccessWithNull(void* name, void** factory)
    {
        *factory = null;
        return 0;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static int FailureWithoutOutput(void* name, void** factory) => unchecked((int)0x80070005);

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static int SuccessWithFactory(void* name, void** factory)
    {
        *factory = (void*)0x5678;
        return 0;
    }
}
