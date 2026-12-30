using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Windows.Input;
using TestComponentCSharp;
using WindowsRuntime;
using WindowsRuntime.InteropServices;
using WindowsRuntime.InteropServices.Marshalling;
using WindowsRuntime.Xaml;

var managedProperties = new ManagedProperties(42);
var instance = new Class();

// Ensure we can use the IProperties interface from the native side.
instance.CopyProperties(managedProperties);
if (managedProperties.ReadWriteProperty != instance.ReadWriteProperty)
{
    return 101;
}

unsafe
{
    // Check for the default interfaces provided by WinRT.Runtime
    Guid IID_IMarshal = new("00000003-0000-0000-c000-000000000046");
    WindowsRuntimeObjectReferenceValue ccwValue = WindowsRuntimeInterfaceMarshaller<IProperties1>.ConvertToUnmanaged(managedProperties, typeof(IProperties1).GUID);
    Marshal.ThrowExceptionForHR(Marshal.QueryInterface((nint)ccwValue.GetThisPtrUnsafe(), IID_IMarshal, out nint marshalCCW));
    if (marshalCCW == IntPtr.Zero)
    {
        return 102;
    }

    // Check for managed implemented interface to ensure not trimmed.
    Guid IID_IUriHandler = new("FF4B4334-2104-537D-812E-67E3856AC7A2");
    Marshal.ThrowExceptionForHR(Marshal.QueryInterface((nint)ccwValue.GetThisPtrUnsafe(), IID_IUriHandler, out nint uriHandlerCCW));
    if (uriHandlerCCW == IntPtr.Zero)
    {
        return 103;
    }

    if (!CheckRuntimeClassName(ccwValue.GetThisPtrUnsafe(), "TestComponentCSharp.IProperties1"))
    {
        return 119;
    }

    // Ensure that interfaces on the vtable / object don't get trimmed even if unused.
    Guid IID_IWarning1 = new("4DB3FA26-4BB1-50EA-8362-98F49651E516");
    Guid IID_IWarningClassOverrides = new("E5635CE4-D483-55AA-86D5-080DC07F0A09");
    Guid IID_IArtist = new("B7233F79-63CF-5AFA-A026-E4F1924F17A1");

    var managedWarningClass = new ManagedWarningClass();
    ccwValue = WindowsRuntimeInterfaceMarshaller<IUriHandler>.ConvertToUnmanaged(managedWarningClass, typeof(IUriHandler).GUID);
    Marshal.ThrowExceptionForHR(Marshal.QueryInterface((nint)ccwValue.GetThisPtrUnsafe(), IID_IWarning1, out nint warningCCW));
    if (warningCCW == IntPtr.Zero)
    {
        return 104;
    }

    Marshal.ThrowExceptionForHR(Marshal.QueryInterface((nint)ccwValue.GetThisPtrUnsafe(), IID_IWarningClassOverrides, out nint warningOverrideCCW));
    if (warningOverrideCCW == IntPtr.Zero)
    {
        return 105;
    }

    Marshal.ThrowExceptionForHR(Marshal.QueryInterface((nint)ccwValue.GetThisPtrUnsafe(), IID_IArtist, out nint artistCCW));
    if (artistCCW == IntPtr.Zero)
    {
        return 106;
    }

    // Testing for overrided name using attribute specified by author on type.
    if (!CheckRuntimeClassName(ccwValue.GetThisPtrUnsafe(), "ManagedWarningClass"))
    {
        return 120;
    }

    var managedWarningClass2 = new ManagedWarningClass2();
    void* ccwPtr = WindowsRuntimeMarshal.ConvertToUnmanaged(managedWarningClass2);
    Marshal.ThrowExceptionForHR(Marshal.QueryInterface((nint)ccwPtr, IID_IWarning1, out nint warningCCW2));
    if (warningCCW2 == IntPtr.Zero)
    {
        return 107;
    }

    Marshal.ThrowExceptionForHR(Marshal.QueryInterface((nint)ccwPtr, IID_IWarningClassOverrides, out nint warningOverrideCCW2));
    if (warningOverrideCCW2 == IntPtr.Zero)
    {
        return 108;
    }

    Guid IID_IProperties1 = new("4BB22177-718B-57C4-8977-CDF2621C781A");
    Guid IID_IProperties2 = new("6090AE4B-83A1-5474-A8D9-AF9B8C8DBD09");

    if (!CheckRuntimeClassName(ccwPtr, "TestComponentCSharp.WarningClass") ||
        !CheckObjectRuntimeClassName(new ManagedWarningClass3(), "TestComponentCSharp.WarningClass") ||
        !CcwExposesInterface(new ManagedWarningClass3(), IID_IProperties2) ||
        !CheckObjectRuntimeClassName(new ManagedIndirectWarningClass(), "TestComponentCSharp.WarningClass") ||
        !CheckObjectRuntimeClassName(new ManagedCustomEquals(), "TestComponentCSharp.UnSealedCustomEquals") ||
        !CheckObjectRuntimeClassName(new ManagedUri(), "TestComponentCSharp.IProperties2"))
    {
        return 151;
    }

    object warningRcw = CreateUniqueRuntimeClassWrapper(new ManagedWarningClass3());
    if (warningRcw.GetType() != typeof(WarningClass) || warningRcw is not IProperties2)
    {
        return 152;
    }

    var managedInterfaceInheritance = new ManagedInterfaceInheritance();
    ccwPtr = WindowsRuntimeMarshal.ConvertToUnmanaged(managedInterfaceInheritance);
    Marshal.ThrowExceptionForHR(Marshal.QueryInterface((nint)ccwPtr, IID_IProperties1, out nint propertiesCCW));
    if (propertiesCCW == IntPtr.Zero)
    {
        return 109;
    }

    Marshal.ThrowExceptionForHR(Marshal.QueryInterface((nint)ccwPtr, IID_IProperties2, out nint properties2CCW));
    if (properties2CCW == IntPtr.Zero)
    {
        return 110;
    }

    if (!CheckRuntimeClassName(ccwPtr, "TestComponentCSharp.IProperties2"))
    {
        return 121;
    }

    Guid IID_IlistInt = new("B939AF5B-B45D-5489-9149-61442C1905FE");
    Guid IID_IEnumerable = new("036D2C08-DF29-41AF-8AA2-D774BE62BA6F");
    var intList = new ManagedIntList();
    ccwPtr = WindowsRuntimeMarshal.ConvertToUnmanaged(intList);
    Marshal.ThrowExceptionForHR(Marshal.QueryInterface((nint)ccwPtr, IID_IlistInt, out nint listIntCCW));
    if (listIntCCW == IntPtr.Zero)
    {
        return 111;
    }

    Marshal.ThrowExceptionForHR(Marshal.QueryInterface((nint)ccwPtr, IID_IEnumerable, out nint enumerableCCW));
    if (enumerableCCW == IntPtr.Zero)
    {
        return 112;
    }

    if (!CheckRuntimeClassName(ccwPtr, "Windows.Foundation.Collections.IVector`1<Int32>"))
    {
        return 122;
    }

    Guid IID_IEnumerableDerived = new("A70EC662-9975-51BB-9A28-82A876E01177");
    Guid IID_IEnumerableComposed = new("BDCEC2FC-5BBE-5A69-989D-222563A811A6");
    Guid IID_IEnumerableIRequiredTwo = new("10879613-0953-58AC-A6C0-817E28DD5A25");
    var derivedList = new ManagedDerivedList();
    ccwPtr = WindowsRuntimeMarshal.ConvertToUnmanaged(derivedList);
    Marshal.ThrowExceptionForHR(Marshal.QueryInterface((nint)ccwPtr, IID_IEnumerableDerived, out nint enumerableDerived));
    if (enumerableDerived == IntPtr.Zero)
    {
        return 113;
    }

    Marshal.ThrowExceptionForHR(Marshal.QueryInterface((nint)ccwPtr, IID_IEnumerableComposed, out nint enumerableComposed));
    if (enumerableComposed == IntPtr.Zero)
    {
        return 114;
    }

    Marshal.ThrowExceptionForHR(Marshal.QueryInterface((nint)ccwPtr, IID_IEnumerableIRequiredTwo, out nint enumerableRequiredTwo));
    if (enumerableRequiredTwo == IntPtr.Zero)
    {
        return 115;
    }

    if (!CheckRuntimeClassName(ccwPtr, "Windows.Foundation.Collections.IVector`1<TestComponent.Derived>"))
    {
        return 123;
    }

    var nestedClass = TestClass2.GetInstance();
    ccwPtr = WindowsRuntimeMarshal.ConvertToUnmanaged(nestedClass);
    Marshal.ThrowExceptionForHR(Marshal.QueryInterface((nint)ccwPtr, IID_IProperties2, out properties2CCW));
    if (properties2CCW == IntPtr.Zero)
    {
        return 116;
    }

    var genericNestedClass = TestClass2.GetGenericInstance();
    ccwPtr = WindowsRuntimeMarshal.ConvertToUnmanaged(genericNestedClass);
    Marshal.ThrowExceptionForHR(Marshal.QueryInterface((nint)ccwPtr, IID_IProperties2, out properties2CCW));
    if (properties2CCW == IntPtr.Zero)
    {
        return 117;
    }

    var managedWarningClassList = new List<ManagedWarningClass>();
    instance.BindableIterableProperty = managedWarningClassList;

    var notifyCollectionChangedActionList = new List<NotifyCollectionChangedAction>();
    instance.BindableIterableProperty = notifyCollectionChangedActionList;

    var nullableDoubleList = new List<double?>();
    instance.BindableIterableProperty = nullableDoubleList;

    var nullableDoubleList2 = new List<System.Nullable<double>>();
    instance.BindableIterableProperty = nullableDoubleList2;

    var nullableHandleList = new List<GCHandle?>();
    instance.BindableIterableProperty = nullableHandleList;

    var customCommand = new CustomCommand() as ICommand;
    ccwPtr = WindowsRuntimeMarshal.ConvertToUnmanaged(customCommand);
    Marshal.ThrowExceptionForHR(Marshal.QueryInterface((nint)ccwPtr, WellKnownInterfaceIIDs.IID_Microsoft_UI_Xaml_Input_ICommand, out var commandCCW));
    if (commandCCW == IntPtr.Zero)
    {
        return 118;
    }

    if (!CheckRuntimeClassName(ccwPtr, "Microsoft.UI.Xaml.Input.ICommand"))
    {
        return 124;
    }
}

TestClass.TestNestedClass();

// These scenarios aren't supported today on AOT, but testing to ensure they
// compile without issues.  They should still work fine outside of AOT.
try
{
    TestClass.TestGenericList<bool>();
}
catch (Exception)
{
    if (RuntimeFeature.IsDynamicCodeCompiled)
    {
        throw;
    }
}

// TODO enable when bindable custom properties are supported.

/*
// Test ICustomProperty
Language language = new Language();
language.Value = 42;
language[1] = "Bindable";

// Used for non-indexer types to avoid passing null.
// Note this isn't checked in non-indexer scenarios.
var ignoredType = typeof(Language);
if (!instance.ValidateBindableProperty(language, "Name", ignoredType, false, true, false, false, typeof(string), null, null, out var retrievedValue) ||
    !instance.ValidateBindableProperty(language, "Value", ignoredType, false, true, true, false, typeof(int), null, 22, out var retrievedValue2) ||
    !instance.ValidateBindableProperty(language, "Item", typeof(int), false, true, true, true, typeof(string), 1, "Language", out var retrievedValue3))
{
    return 125;
}

// Validate previous values
if ((string)retrievedValue != "Language" || (int)retrievedValue2 != 42 || (string)retrievedValue3 != "Bindable")
{
    return 126;
}

// Validate if values got set during ValidateBindableProperty via ICustomProperty
if (language.Value != 22 || language[1] != "Language")
{
    return 127;
}

Language2 language2 = new Language2();
// Test private property not found
if (instance.ValidateBindableProperty(language2, "Number", ignoredType, true, true, true, false, typeof(int), null, null, out _))
{
    return 128;
}

// Test private accessors not found
if (!instance.ValidateBindableProperty(language2, "SetOnly", ignoredType, false, false, true, false, typeof(string), null, "One", out _) ||
    !instance.ValidateBindableProperty(language2, "PrivateSet", ignoredType, false, true, false, false, typeof(string), null, "Two", out var retrievedValue4) ||
    !instance.ValidateBindableProperty(language2, "StaticDouble", ignoredType, false, true, true, false, typeof(double), null, 5.0, out var retrievedValue11))
{
    return 129;
}

// Set during SetOnly call.
if ((string)retrievedValue4 != "One" ||
    (double)retrievedValue11 != 4.0 || Language2.StaticDouble != 5.0)
{
    return 130;
}

Language4 language4 = new Language4();
// Test internal property not found
if (instance.ValidateBindableProperty(language4, "Name", ignoredType, true, true, false, false, typeof(string), null, null, out _))
{
    return 131;
}

// Validate generic scenarios
Language5<int> language5 = new Language5<int>();
language5.Value = 5;
if (!instance.ValidateBindableProperty(language5, "Value", ignoredType, false, true, true, false, typeof(int), null, 2, out var retrievedValue5))
{
    return 132;
}

if ((int)retrievedValue5 != 5 || language5.Value != 2)
{
    return 133;
}

Language5<object> language6 = new Language5<object>();
language6.Value = language2;
language6.Number = 4;
if (!instance.ValidateBindableProperty(language6, "Value", ignoredType, false, true, true, false, typeof(object), null, language, out var retrievedValue6) ||
    !instance.ValidateBindableProperty(language6, "Number", ignoredType, false, true, true, false, typeof(int), null, 2, out var retrievedValue7))
{
    return 133;
}

if (retrievedValue6 != language2 || language6.Value != language ||
    (int)retrievedValue7 != 4 || language6.Number != 2)
{
    return 134;
}

// Validate dervied scenarios
LanguageDervied languageDervied = new LanguageDervied();
languageDervied.Value = 22;
LanguageDervied2 languageDervied2 = new LanguageDervied2();
languageDervied2.Value = 11;
languageDervied2.Derived = 22;

if (!instance.ValidateBindableProperty(languageDervied, "Derived", ignoredType, false, true, false, false, typeof(int), null, null, out var retrievedValue8) ||
    // Not projected as custom property
    instance.ValidateBindableProperty(languageDervied, "Value", ignoredType, true, true, true, false, typeof(int), null, 33, out var _) ||
    !instance.ValidateBindableProperty(languageDervied2, "Derived", ignoredType, false, true, true, false, typeof(int), null, 2, out var retrievedValue9) ||
    !instance.ValidateBindableProperty(languageDervied2, "Name", ignoredType, false, true, false, false, typeof(string), null, null, out var retrievedValue10))
{
    return 135;
}

if ((int)retrievedValue8 != 4 ||
    (int)retrievedValue9 != 22 || languageDervied2.Derived != 2 ||
    (string)retrievedValue10 != "Language")
{
    return 136;
}
*/

// TODO enable when determined if this should throw or just marshal as object.

/*
if (RunAndGetException(() => WindowsRuntimeObjectMarshaller.ConvertToUnmanaged(new ManagedOnlyClass())) is not NotSupportedException)
{
    return 137;
}

if (RunAndGetException(() => WindowsRuntimeObjectMarshaller.ConvertToUnmanaged(new ManagedOnlyStruct())) is not NotSupportedException)
{
    return 138;
}
*/

// Probe the vector IID directly: 3.0 can choose a covariant interface for the runtime class name
if (!CcwExposesInterface(BoxListViaTernary(true), new Guid("B939AF5B-B45D-5489-9149-61442C1905FE")))
{
    return 139;
}

if (!CcwExposesInterface(BoxListViaTernary(false), new Guid("98B9ACC1-4B56-532E-AC73-03D5291CCA90")))
{
    return 140;
}

if (!CcwExposesInterface(BoxListViaSwitch(0), new Guid("381832A4-3C25-53A4-9BB7-F33ECDCF044F")))
{
    return 141;
}

if (!CcwExposesInterface(BoxListViaSwitch(1), new Guid("61CF693F-DB4C-579F-B905-5DD3D23CFD4D")))
{
    return 142;
}

object[] boxedObjects = [new Class(), new Class()];
if (!CheckObjectRuntimeClassName(boxedObjects, "Windows.Foundation.IReferenceArray`1<Object>"))
{
    return 143;
}

if (!ArrayExposesInspectableInterfaces(boxedObjects))
{
    return 144;
}

if (!ArrayExposesInspectableInterfaces(new IProperties1[] { new Class() }))
{
    return 145;
}

// Projected arrays retain their typed runtime names as well as supporting inspectable unboxing
Class[] boxedClasses = [new Class()];
if (!CheckObjectRuntimeClassName(boxedClasses, "Windows.Foundation.IReferenceArray`1<TestComponentCSharp.Class>") ||
    !ArrayExposesInspectableInterfaces(boxedClasses))
{
    return 146;
}

ManagedProperties[] boxedManagedObjects = [new ManagedProperties(1)];
if (!CheckObjectRuntimeClassName(boxedManagedObjects, "Windows.Foundation.IReferenceArray`1<Object>") ||
    !ArrayExposesInspectableInterfaces(boxedManagedObjects))
{
    return 147;
}

// Round-trip a boxed array of projected objects through native and back, verifying each element marshals.
var roundTripElement0 = new Class() { IntProperty = 42 };
var roundTripElement1 = new Class() { IntProperty = 123 };
object[] roundTripped = Class.UnboxObjectArray(new object[] { roundTripElement0, roundTripElement1 });
if (roundTripped.Length != 2 ||
    !ReferenceEquals(roundTripped[0], roundTripElement0) ||
    !ReferenceEquals(roundTripped[1], roundTripElement1) ||
    ((Class)roundTripped[0]).IntProperty != 42 ||
    ((Class)roundTripped[1]).IntProperty != 123)
{
    return 148;
}

if (!CcwExposesInterface(BoxListViaCast(), new Guid("542F9937-560B-524F-B055-BB7E46D31DE0")))
{
    return 149;
}

var bindable = new BindableGenericProperties();
foreach ((string name, Guid iid) in new (string, Guid)[]
{
    (nameof(BindableGenericProperties.Initializer), new("FE60584C-D4C8-544B-BC8E-53DC14F9A065")),
    (nameof(BindableGenericProperties.Expression), new("534832ED-2A03-5604-890D-5A928CD427B9")),
    (nameof(BindableGenericProperties.Body), new("CF4A637F-456A-5A47-A927-BCF07FC69901"))
})
{
    if (!instance.ValidateBindableProperty(bindable, name, typeof(object), false, true, false, false,
        typeof(object), null, null, out object value) || !CcwExposesInterface(value, in iid))
    {
        return 150;
    }
}

return 100;


[DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
[DllImport("api-ms-win-core-winrt-string-l1-1-0.dll", CallingConvention = CallingConvention.StdCall, ExactSpelling = true)]
static extern unsafe char* WindowsGetStringRawBuffer(IntPtr hstring, uint* length);

[DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
[DllImport("api-ms-win-core-winrt-string-l1-1-0.dll", CallingConvention = CallingConvention.StdCall, ExactSpelling = true)]
static extern int WindowsDeleteString(IntPtr hstring);

/*
static Exception RunAndGetException(Action action)
{
    try
    {
        action();

        return null;
    }
    catch (Exception e)
    {
        return e;
    }
}
*/

static unsafe bool CheckRuntimeClassName(void* ptr, string expected)
{
    Marshal.ThrowExceptionForHR(Marshal.QueryInterface((nint)ptr, WellKnownInterfaceIIDs.IID_IInspectable, out nint inspectablePtr));

    void* __retval = default;
    try
    {
        Marshal.ThrowExceptionForHR(((delegate* unmanaged[MemberFunction]<void*, void**, int>)(*(void***)inspectablePtr)[4])((void*)inspectablePtr, &__retval));

        uint length;
        char* buffer = WindowsGetStringRawBuffer((IntPtr)__retval, &length);
        string actual = new string(buffer, 0, (int)length);
        if (actual != expected)
        {
            Console.Error.WriteLine($"Expected runtime class name '{expected}', got '{actual}'.");
        }

        return expected == actual;
    }
    finally
    {
        WindowsDeleteString((IntPtr)__retval);
        _ = Marshal.Release(inspectablePtr);
    }
}

static unsafe bool CheckObjectRuntimeClassName(object value, string expected)
{
    void* ccw = WindowsRuntimeMarshal.ConvertToUnmanaged(value);
    try
    {
        return CheckRuntimeClassName(ccw, expected);
    }
    finally
    {
        WindowsRuntimeMarshal.Free(ccw);
    }
}

static unsafe object CreateUniqueRuntimeClassWrapper(object value)
{
    [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
    [return: UnsafeAccessorType("WindowsRuntime.InteropServices.WindowsRuntimeComWrappers, WinRT.Runtime")]
    static extern object CreateComWrappers();

    void* ccw = WindowsRuntimeMarshal.ConvertToUnmanaged(value);
    try
    {
        return ((ComWrappers)CreateComWrappers()).GetOrCreateObjectForComInstance((nint)ccw, CreateObjectFlags.UniqueInstance);
    }
    finally
    {
        WindowsRuntimeMarshal.Free(ccw);
    }
}

static bool ArrayExposesInspectableInterfaces(object value) =>
    CcwExposesInterface(value, new Guid("9CD7A84F-0C80-59C5-B44E-977841BB43D9")) &&
    CcwExposesInterface(value, new Guid("4BD682DD-7554-40E9-9A9B-82654EDE7E62"));

static unsafe bool CcwExposesInterface(object value, in Guid iid)
{
    void* ccw = WindowsRuntimeMarshal.ConvertToUnmanaged(value);
    try
    {
        if (Marshal.QueryInterface((nint)ccw, in iid, out nint result) != 0)
        {
            return false;
        }

        _ = Marshal.Release(result);

        return true;
    }
    finally
    {
        WindowsRuntimeMarshal.Free(ccw);
    }
}

static object BoxListViaCast() => (object)new List<short>();

// Boxes a generic list through a conditional (ternary) expression, so the concrete element types are only
// ever reachable through the ternary branches (see issue #1947).
static object BoxListViaTernary(bool flag)
{
    object boxed = flag ? new List<int>() : (object)new List<string>();
    return boxed;
}

// Same as 'BoxListViaTernary', but exercising a switch expression instead of a conditional expression.
static object BoxListViaSwitch(int selector)
{
    object boxed = selector switch
    {
        0 => new List<byte>(),
        _ => (object)new List<float>()
    };
    return boxed;
}

[GeneratedCustomPropertyProvider]
sealed partial class BindableGenericProperties
{
    public object Initializer { get; } = new List<ushort>();
    public object Expression => new List<uint>();
    public object Body
    {
        get
        {
            return new List<ulong>();
        }
    }
}

sealed partial class ManagedProperties : IProperties1, IUriHandler
{
    private readonly int _value;

    public ManagedProperties(int value)
    {
        _value = value;
    }

    public int ReadWriteProperty => _value;

    public void AddUriHandler(ProvideUri provideUri)
    {
        _ = provideUri();
    }

    void IUriHandler.AddUriHandler(ProvideUri provideUri) => AddUriHandler(provideUri);
}

[WindowsRuntimeClassName("ManagedWarningClass")]
sealed partial class ManagedWarningClass : WarningClass, IUriHandler, IArtist
{
    public int Test => 4;

    public void AddUriHandler(ProvideUri provideUri)
    {
        _ = provideUri();
    }

    public void Draw()
    {
    }

    public void Draw(int _)
    {
    }

    public int DrawTo()
    {
        return 0;
    }

    void IUriHandler.AddUriHandler(ProvideUri provideUri) => AddUriHandler(provideUri);
}

// Used to test interfaces on base class where
// the child class has no WinRT interfaces.
sealed partial class ManagedWarningClass2 : WarningClass
{
}

sealed class ManagedWarningClass3 : WarningClass, IProperties2
{
    public int ReadWriteProperty { get; set; }
}

abstract class ManagedWarningClassIntermediate : WarningClass
{
}

sealed class ManagedIndirectWarningClass : ManagedWarningClassIntermediate
{
}

sealed class ManagedCustomEquals : UnSealedCustomEquals
{
}

sealed class ManagedUri : Uri, IProperties2
{
    public ManagedUri() : base("https://example.test/") { }

    public int ReadWriteProperty { get; set; }
}

sealed partial class ManagedInterfaceInheritance : IProperties2
{
    private int _value;

    public int ReadWriteProperty { get => _value; set => _value = value; }
}

sealed partial class ManagedIntList : IList<int>
{
    public int this[int index] { get => throw new NotImplementedException(); set => throw new NotImplementedException(); }

    public int Count => throw new NotImplementedException();

    public bool IsReadOnly => throw new NotImplementedException();

    public void Add(int item)
    {
        throw new NotImplementedException();
    }

    public void Clear()
    {
        throw new NotImplementedException();
    }

    public bool Contains(int item)
    {
        throw new NotImplementedException();
    }

    public void CopyTo(int[] array, int arrayIndex)
    {
        throw new NotImplementedException();
    }

    public IEnumerator<int> GetEnumerator()
    {
        throw new NotImplementedException();
    }

    public int IndexOf(int item)
    {
        throw new NotImplementedException();
    }

    public void Insert(int index, int item)
    {
        throw new NotImplementedException();
    }

    public bool Remove(int item)
    {
        throw new NotImplementedException();
    }

    public void RemoveAt(int index)
    {
        throw new NotImplementedException();
    }

    IEnumerator IEnumerable.GetEnumerator()
    {
        throw new NotImplementedException();
    }
}

sealed partial class ManagedDerivedList : IList<TestComponent.Derived>
{
    public TestComponent.Derived this[int index] { get => throw new NotImplementedException(); set => throw new NotImplementedException(); }

    public int Count => throw new NotImplementedException();

    public bool IsReadOnly => throw new NotImplementedException();

    public void Add(TestComponent.Derived item)
    {
        throw new NotImplementedException();
    }

    public void Clear()
    {
        throw new NotImplementedException();
    }

    public bool Contains(TestComponent.Derived item)
    {
        throw new NotImplementedException();
    }

    public void CopyTo(TestComponent.Derived[] array, int arrayIndex)
    {
        throw new NotImplementedException();
    }

    public IEnumerator<TestComponent.Derived> GetEnumerator()
    {
        throw new NotImplementedException();
    }

    public int IndexOf(TestComponent.Derived item)
    {
        throw new NotImplementedException();
    }

    public void Insert(int index, TestComponent.Derived item)
    {
        throw new NotImplementedException();
    }

    public bool Remove(TestComponent.Derived item)
    {
        throw new NotImplementedException();
    }

    public void RemoveAt(int index)
    {
        throw new NotImplementedException();
    }

    IEnumerator IEnumerable.GetEnumerator()
    {
        throw new NotImplementedException();
    }
}

sealed class TestClass
{
    // Testing various nested and generic classes on vtable lookup table.
    public static void TestNestedClass()
    {
        var instance = new Class();
        var nestedClassList = new List<NestedClass>();
        instance.BindableIterableProperty = nestedClassList;

        var nestedClassList2 = new List<NestedClass.NestedClass2>();
        instance.BindableIterableProperty = nestedClassList2;

        var nestedClassList3 = new List<NestedGenericClass<int>>();
        instance.BindableIterableProperty = nestedClassList3;

        var nestedClassList4 = new List<NestedGenericClass<int>.NestedClass2>();
        instance.BindableIterableProperty = nestedClassList4;

        var nestedClassList5 = new List<NestedGenericClass<NestedGenericClass<int>.NestedClass2>.NestedClass2>();
        instance.BindableIterableProperty = nestedClassList5;

        var nestedClassList6 = new List<NestedGenericClass<int>.NestedClass3<double>>();
        instance.BindableIterableProperty = nestedClassList6;
    }

    public static void TestGenericList<T>()
    {
        var instance = new Class();
        var nestedClassList = new List<T>();
        instance.BindableIterableProperty = nestedClassList;
    }

#pragma warning disable CsWinRT1028 // Class is not marked partial
    sealed class NestedClass : IProperties2
    {
        private int _value;
        public int ReadWriteProperty { get => _value; set => _value = value; }

        internal sealed class NestedClass2 : IProperties2
        {
            private int _value;
            public int ReadWriteProperty { get => _value; set => _value = value; }
        }
    }

    sealed class NestedGenericClass<T> : IProperties2
    {
        private int _value;
        public int ReadWriteProperty { get => _value; set => _value = value; }

        internal sealed class NestedClass2 : IProperties2
        {
            private int _value;
            public int ReadWriteProperty { get => _value; set => _value = value; }
        }

        internal sealed class NestedClass3<S> : IProperties2
        {
            private int _value;
            public int ReadWriteProperty { get => _value; set => _value = value; }
        }
    }
#pragma warning restore CsWinRT1028 // Class is not marked partial
}

partial class TestClass2
{
    private partial class NestedTestClass : IProperties2
    {
        private int _value;
        public int ReadWriteProperty { get => _value; set => _value = value; }
    }

    // Implements non WinRT generic interface to test WinRTExposedType attribute
    // generated during these scenarios.
    private partial class GenericNestedTestClass<T> : IProperties2, IComparer<T>
    {
        private int _value;
        public int ReadWriteProperty { get => _value; set => _value = value; }

#nullable enable
        public int Compare(T? x, T? y)
        {
            return 1;
        }
#nullable restore
    }

    internal static IProperties2 GetInstance()
    {
        return new NestedTestClass();
    }

    internal static IProperties2 GetGenericInstance()
    {
        return new GenericNestedTestClass<int>();
    }
}

class TestClass3
{
    // Making sure it compiles if the parent class isn't partial, but the actual class is.
#pragma warning disable CsWinRT1028 // Class is not marked partial
    partial class NestedTestClass2 : IProperties2
#pragma warning restore CsWinRT1028 // Class is not marked partial
    {
        private int _value;
        public int ReadWriteProperty { get => _value; set => _value = value; }
    }
}
sealed partial class CustomCommand : ICommand
{
    public event EventHandler CanExecuteChanged;

    public bool CanExecute(object parameter)
    {
        throw new NotImplementedException();
    }

    public void Execute(object parameter)
    {
        throw new NotImplementedException();
    }
}

// [GeneratedBindableCustomProperty([nameof(Name), nameof(Value)], [typeof(int)])]
partial class Language
{
    private readonly string[] _values = new string[4];

    public string Name { get; init; } = "Language";
    public int Value { get; set; }
    public string this[int i]
    {
        get => _values[i];
        set => _values[i] = value;
    }
}

// [global::WinRT.GeneratedBindableCustomProperty([nameof(Name), nameof(Derived)], [typeof(int)])]
partial class LanguageDervied : Language
{
    public int Derived { get; } = 4;
}

// [WinRT.GeneratedBindableCustomProperty]
partial class LanguageDervied2 : Language
{
    public int Derived { get; set; }
}

// Testing code compiles when not marked partial
// [GeneratedBindableCustomProperty]
#pragma warning disable CsWinRT1028 // Class is not marked partial
class LanguageDervied3 : Language
#pragma warning restore CsWinRT1028 // Class is not marked partial
{
    public int Derived { get; set; }
}

class ParentClass
{
    // Testing code compiles when not marked partial
    // [GeneratedBindableCustomProperty]
#pragma warning disable CsWinRT1028 // Class is not marked partial
    partial class LanguageDervied3 : Language
#pragma warning restore CsWinRT1028 // Class is not marked partial
    {
        public int Derived { get; set; }
    }
}


// [GeneratedBindableCustomPropertyAttribute]
sealed partial class Language2
{
    public string Name { get; } = "Language2";
    public string[] Value { get; set; }
    private int Number { get; set; }
    public string SetOnly
    {
        set
        {
            PrivateSet = value;
        }
    }
    public string PrivateSet { get; private set; } = "PrivateSet";
    public static double StaticDouble { get; set; } = 4.0;
    public ManagedProperties ManagedProperties { get; set; } = new(4);
}

// [GeneratedBindableCustomProperty]
sealed partial class Language4
{
    internal string Name { get; }
    private int Number { get; set; }
}

// [GeneratedBindableCustomProperty]
sealed partial class Language5<T>
{
    private readonly Dictionary<T, T> _values = new();

    public T Value { get; set; }
    public int Number { get; set; }
    public T this[T i]
    {
        get => _values[i];
        set => _values[i] = value;
    }
}

namespace Test
{
    namespace Test2
    {
        sealed partial class Nested
        {
            // [GeneratedBindableCustomProperty([nameof(Value)], [])]
            sealed partial class Language3 : IProperties2
            {
                private readonly string[] _values = new string[4];

                public string Name { get; }
                public int Value { get; set; }
                public string this[int i]
                {
                    get => _values[i];
                    set => _values[i] = value;
                }
                private int Number { get; set; }
                public int ReadWriteProperty { get => throw new NotImplementedException(); set => throw new NotImplementedException(); }
            }
        }
    }
}

[WindowsRuntimeManagedOnlyType]
public sealed partial class ManagedOnlyClass
{
}

[WindowsRuntimeManagedOnlyType]
public partial struct ManagedOnlyStruct
{
}