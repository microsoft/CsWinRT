// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using AsmResolver.DotNet;
using AsmResolver.DotNet.Signatures;
using WindowsRuntime.InteropGenerator.Discovery;
using WindowsRuntime.InteropGenerator.Errors;
using WindowsRuntime.InteropGenerator.Models;

namespace WindowsRuntime.InteropGenerator.Generation;

/// <summary>
/// Global state tracking type for <see cref="InteropGenerator"/>, specifically for the discovery phase.
/// </summary>
/// <param name="runtimeContext">The runtime context for this invocation.</param>
/// <param name="signatureComparer">The resolution-aware, version-agnostic signature comparer.</param>
internal sealed class InteropGeneratorDiscoveryState(RuntimeContext runtimeContext, SignatureComparer signatureComparer)
{
    /// <summary>Backing field for <see cref="Modules"/>.</summary>
    private readonly ConcurrentDictionary<string, ModuleDefinition> _modules = [];

    /// <summary>Cached module discovery decisions for this invocation.</summary>
    private readonly ConcurrentDictionary<ModuleDefinition, bool> _moduleProcessingDecisions = new(ReferenceEqualityComparer.Instance);

    /// <summary>Backing field for <see cref="DispatchIndex"/>.</summary>
    private MethodDispatchIndex? _dispatchIndex;

    /// <summary>The concrete receivers eligible for the optimized <c>IVector&lt;string&gt;.IndexOf</c> implementation.</summary>
    private readonly HashSet<TypeSignature> _optimizedListSearchTypes = new(signatureComparer);

    /// <summary>The concrete receivers eligible for the optimized <c>IVectorView&lt;string&gt;.IndexOf</c> implementation.</summary>
    private readonly HashSet<TypeSignature> _optimizedReadOnlyListSearchTypes = new(signatureComparer);

    /// <summary>Backing field for <see cref="WindowsRuntimeSdkProjectionModule"/>.</summary>
    private ModuleDefinition? _windowsRuntimeSdkProjectionModule;

    /// <summary>Backing field for <see cref="WindowsRuntimeSdkXamlProjectionModule"/>.</summary>
    private ModuleDefinition? _windowsRuntimeSdkXamlProjectionModule;

    /// <summary>Backing field for <see cref="WindowsRuntimeProjectionModule"/>.</summary>
    private ModuleDefinition? _windowsRuntimeProjectionModule;

    /// <summary>Backing field for <see cref="WindowsRuntimeComponentModule"/>.</summary>
    private ModuleDefinition? _windowsRuntimeComponentModule;

    /// <summary>Backing field for <see cref="TypeHierarchyEntries"/>.</summary>
    private readonly ConcurrentDictionary<string, string> _typeHierarchyEntries = [];

    /// <summary>Backing field for <see cref="IEnumerator1Types"/>.</summary>
    private readonly ConcurrentDictionary<GenericInstanceTypeSignature, byte> _ienumerator1Types = new(signatureComparer);

    /// <summary>Backing field for <see cref="IEnumerable1Types"/>.</summary>
    private readonly ConcurrentDictionary<GenericInstanceTypeSignature, byte> _ienumerable1Types = new(signatureComparer);

    /// <summary>Backing field for <see cref="IList1Types"/>.</summary>
    private readonly ConcurrentDictionary<GenericInstanceTypeSignature, byte> _ilist1Types = new(signatureComparer);

    /// <summary>Backing field for <see cref="IReadOnlyList1Types"/>.</summary>
    private readonly ConcurrentDictionary<GenericInstanceTypeSignature, byte> _ireadOnlyList1Types = new(signatureComparer);

    /// <summary>Backing field for <see cref="IDictionary2Types"/>.</summary>
    private readonly ConcurrentDictionary<GenericInstanceTypeSignature, byte> _idictionary2Types = new(signatureComparer);

    /// <summary>Backing field for <see cref="IReadOnlyDictionary2Types"/>.</summary>
    private readonly ConcurrentDictionary<GenericInstanceTypeSignature, byte> _ireadOnlyDictionary2Types = new(signatureComparer);

    /// <summary>Backing field for <see cref="IObservableVector1Types"/>.</summary>
    private readonly ConcurrentDictionary<GenericInstanceTypeSignature, byte> _iobservableVector1Types = new(signatureComparer);

    /// <summary>Backing field for <see cref="IObservableMap2Types"/>.</summary>
    private readonly ConcurrentDictionary<GenericInstanceTypeSignature, byte> _iobservableMap2Types = new(signatureComparer);

    /// <summary>Backing field for <see cref="IMapChangedEventArgs1Types"/>.</summary>
    private readonly ConcurrentDictionary<GenericInstanceTypeSignature, byte> _imapChangedEventArgs1Types = new(signatureComparer);

    /// <summary>Backing field for <see cref="IAsyncActionWithProgress1Types"/>.</summary>
    private readonly ConcurrentDictionary<GenericInstanceTypeSignature, byte> _iasyncActionWithProgress1Types = new(signatureComparer);

    /// <summary>Backing field for <see cref="IAsyncOperation1Types"/>.</summary>
    private readonly ConcurrentDictionary<GenericInstanceTypeSignature, byte> _iasyncOperation1Types = new(signatureComparer);

    /// <summary>Backing field for <see cref="IAsyncOperationWithProgress2Types"/>.</summary>
    private readonly ConcurrentDictionary<GenericInstanceTypeSignature, byte> _iasyncOperationWithProgress2Types = new(signatureComparer);

    /// <summary>Backing field for <see cref="GenericDelegateTypes"/>.</summary>
    private readonly ConcurrentDictionary<GenericInstanceTypeSignature, byte> _genericDelegateTypes = new(signatureComparer);

    /// <summary>Backing field for <see cref="KeyValuePairTypes"/>.</summary>
    private readonly ConcurrentDictionary<GenericInstanceTypeSignature, byte> _keyValuePairTypes = new(signatureComparer);

    /// <summary>Backing field to support <see cref="TryMarkUserDefinedType"/>.</summary>
    private readonly ConcurrentDictionary<TypeSignature, byte> _markedUserDefinedTypes = new(signatureComparer);

    /// <summary>Backing field to support <see cref="TryMarkSzArrayType"/>.</summary>
    private readonly ConcurrentDictionary<TypeSignature, byte> _markedSzArrayTypes = new(signatureComparer);

    /// <summary>Backing field to support <see cref="TryMarkWindowsRuntimeGenericInterfaceTypeInstance"/>.</summary>
    private readonly ConcurrentDictionary<TypeSignature, byte> _markedWindowsRuntimeGenericInterfaceTypeInstances = new(signatureComparer);

    /// <summary>Backing field for <see cref="UserDefinedAndVtableTypes"/>.</summary>
    private readonly ConcurrentDictionary<TypeSignature, TypeSignatureEquatableSet> _userDefinedTypes = new(signatureComparer);

    /// <summary>Backing field for <see cref="RuntimeClassNameOnlyTypes"/>.</summary>
    private readonly ConcurrentDictionary<TypeSignature, byte> _runtimeClassNameOnlyTypes = new(signatureComparer);

    /// <summary>Backing field for <see cref="SzArrayAndVtableTypes"/>.</summary>
    private readonly ConcurrentDictionary<SzArrayTypeSignature, TypeSignatureEquatableSet> _szArrayTypes = new(signatureComparer);

    /// <summary>Backing field for <see cref="UserDefinedVtableTypes"/>.</summary>
    /// <remarks>
    /// The value is also <see cref="TypeSignatureEquatableSet"/> so we can de-duplicate equivalent sets across different maps (e.g. <see cref="_userDefinedTypes"/>).
    /// </remarks>
    private readonly ConcurrentDictionary<TypeSignatureEquatableSet, TypeSignatureEquatableSet> _userDefinedVtableTypes = [];

    /// <summary>
    /// The mapping of all types that failed resolution.
    /// </summary>
    private readonly ConcurrentDictionary<(TypeSignature, ModuleDefinition), byte> _failedResolutionTypes = new(signatureComparer.MakeValueTupleLeftComparer<ModuleDefinition>());

    /// <summary>The reusable interface-set builders for this invocation.</summary>
    private readonly ConcurrentBag<TypeSignatureEquatableSet.Builder> _interfaceSetBuilders = [];

    /// <summary>
    /// Indicates whether the current state is readonly.
    /// </summary>
    private volatile bool _isReadOnly;

    /// <summary>
    /// Indicates whether any of the loaded modules reference the WinRT runtime .dll version 2.
    /// </summary>
    private volatile bool _hasWinRTRuntimeDllVersion2References;

    /// <summary>Whether any input module references the IID lookup API.</summary>
    private volatile bool _hasIidLookupReferences;

    /// <summary>
    /// Gets the runtime context to use for the current invocation.
    /// </summary>
    public RuntimeContext RuntimeContext { get; } = runtimeContext;

    /// <summary>
    /// Gets the comparer shared by discovery and emission.
    /// </summary>
    public SignatureComparer SignatureComparer { get; } = signatureComparer;

    /// <summary>
    /// Gets the read-only dispatch metadata index created after loading all input modules.
    /// </summary>
    public MethodDispatchIndex DispatchIndex => _dispatchIndex ?? throw new InvalidOperationException("Dispatch metadata has not been indexed.");

    /// <summary>
    /// Gets the cross-module contexts collected by the generic discovery enumerations.
    /// </summary>
    public required DispatchContextRegistry GenericDispatchContexts { get; init; }

    /// <summary>
    /// Gets the cross-module contexts collected by the SZ-array discovery enumerations.
    /// </summary>
    public required DispatchContextRegistry SzArrayDispatchContexts { get; init; }

    /// <summary>
    /// Gets the corlib references for the application's target framework.
    /// </summary>
    public required CorLibTypeFactory CorLibTypeFactory { get; init; }

    /// <summary>
    /// Gets the set of assembly names (without extension) explicitly opted in for analysis via
    /// <c>CsWinRTMarshallingEnabledAssembly</c>, regardless of the marshalling mode. The set uses a
    /// case-insensitive comparer, and is empty if no assemblies were opted in.
    /// </summary>
    public required IReadOnlySet<string> MarshallingEnabledAssemblyNames { get; init; }

    /// <summary>
    /// Gets the set of assembly names (without extension) explicitly excluded from analysis via
    /// <c>CsWinRTMarshallingDisabledAssembly</c>. The set uses a case-insensitive comparer.
    /// </summary>
    public required IReadOnlySet<string> MarshallingDisabledAssemblyNames { get; init; }

    /// <summary>
    /// Gets the loaded modules.
    /// </summary>
    public IReadOnlyDictionary<string, ModuleDefinition> Modules => _modules;

    /// <summary>
    /// Checks whether an assembly is explicitly excluded from discovery.
    /// </summary>
    /// <param name="module">The module to check.</param>
    /// <returns>Whether the module is excluded.</returns>
    public bool IsMarshallingDisabledModule(ModuleDefinition module)
    {
        return
            module.Assembly?.Name is { } assemblyName &&
            MarshallingDisabledAssemblyNames.Contains(assemblyName.Value);
    }

    /// <summary>
    /// Gets or computes whether a module should be analyzed for discovery.
    /// </summary>
    /// <param name="module">The module to check.</param>
    /// <param name="evaluate">The policy to evaluate when the module is not cached.</param>
    /// <returns>Whether the module should be analyzed.</returns>
    public bool GetOrAddModuleProcessingDecision(ModuleDefinition module, Func<ModuleDefinition, bool> evaluate)
    {
        ThrowIfReadOnly();

        return _moduleProcessingDecisions.GetOrAdd(module, evaluate);
    }

    /// <summary>
    /// Gets the <see cref="ModuleDefinition"/> for <c>WinRT.Sdk.Projection.dll</c>.
    /// </summary>
    public ModuleDefinition? WindowsRuntimeSdkProjectionModule => _windowsRuntimeSdkProjectionModule;

    /// <summary>
    /// Gets the <see cref="ModuleDefinition"/> for <c>WinRT.Sdk.Xaml.Projection.dll</c>.
    /// </summary>
    public ModuleDefinition? WindowsRuntimeSdkXamlProjectionModule => _windowsRuntimeSdkXamlProjectionModule;

    /// <summary>
    /// Gets the <see cref="ModuleDefinition"/> for <c>WinRT.Projection.dll</c>.
    /// </summary>
    public ModuleDefinition? WindowsRuntimeProjectionModule => _windowsRuntimeProjectionModule;

    /// <summary>
    /// Gets the <see cref="ModuleDefinition"/> for <c>WinRT.Component.dll</c>.
    /// </summary>
    public ModuleDefinition? WindowsRuntimeComponentModule => _windowsRuntimeComponentModule;

    /// <summary>
    /// Gets the type hierarchy entries.
    /// </summary>
    public IReadOnlyDictionary<string, string> TypeHierarchyEntries => _typeHierarchyEntries;

    /// <summary>
    /// Gets all <see cref="IEnumerator{T}"/> types.
    /// </summary>
    public IReadOnlyCollection<GenericInstanceTypeSignature> IEnumerator1Types => (IReadOnlyCollection<GenericInstanceTypeSignature>)_ienumerator1Types.Keys;

    /// <summary>
    /// Gets all <see cref="IEnumerable{T}"/> types.
    /// </summary>
    public IReadOnlyCollection<GenericInstanceTypeSignature> IEnumerable1Types => (IReadOnlyCollection<GenericInstanceTypeSignature>)_ienumerable1Types.Keys;

    /// <summary>
    /// Gets all <see cref="IList{T}"/> types.
    /// </summary>
    public IReadOnlyCollection<GenericInstanceTypeSignature> IList1Types => (IReadOnlyCollection<GenericInstanceTypeSignature>)_ilist1Types.Keys;

    /// <summary>
    /// Gets all <see cref="IReadOnlyList{T}"/> types.
    /// </summary>
    public IReadOnlyCollection<GenericInstanceTypeSignature> IReadOnlyList1Types => (IReadOnlyCollection<GenericInstanceTypeSignature>)_ireadOnlyList1Types.Keys;

    /// <summary>
    /// Gets all <see cref="IDictionary{TKey, TValue}"/> types.
    /// </summary>
    public IReadOnlyCollection<GenericInstanceTypeSignature> IDictionary2Types => (IReadOnlyCollection<GenericInstanceTypeSignature>)_idictionary2Types.Keys;

    /// <summary>
    /// Gets all <see cref="IReadOnlyDictionary{TKey, TValue}"/> types.
    /// </summary>
    public IReadOnlyCollection<GenericInstanceTypeSignature> IReadOnlyDictionary2Types => (IReadOnlyCollection<GenericInstanceTypeSignature>)_ireadOnlyDictionary2Types.Keys;

    /// <summary>
    /// Gets all <c>Windows.Foundation.Collections.IObservableVector&lt;T&gt;</c> types.
    /// </summary>
    public IReadOnlyCollection<GenericInstanceTypeSignature> IObservableVector1Types => (IReadOnlyCollection<GenericInstanceTypeSignature>)_iobservableVector1Types.Keys;

    /// <summary>
    /// Gets all <c>Windows.Foundation.Collections.IObservableMap&lt;K, V&gt;</c> types.
    /// </summary>
    public IReadOnlyCollection<GenericInstanceTypeSignature> IObservableMap2Types => (IReadOnlyCollection<GenericInstanceTypeSignature>)_iobservableMap2Types.Keys;

    /// <summary>
    /// Gets all <c>Windows.Foundation.Collections.IMapChangedEventArgs&lt;K&gt;</c> types.
    /// </summary>
    public IReadOnlyCollection<GenericInstanceTypeSignature> IMapChangedEventArgs1Types => (IReadOnlyCollection<GenericInstanceTypeSignature>)_imapChangedEventArgs1Types.Keys;

    /// <summary>
    /// Gets all <c>Windows.Foundation.IAsyncActionWithProgress&lt;TProgress&gt;</c> types.
    /// </summary>
    public IReadOnlyCollection<GenericInstanceTypeSignature> IAsyncActionWithProgress1Types => (IReadOnlyCollection<GenericInstanceTypeSignature>)_iasyncActionWithProgress1Types.Keys;

    /// <summary>
    /// Gets all <c>Windows.Foundation.IAsyncOperation&lt;TResult&gt;</c> types.
    /// </summary>
    public IReadOnlyCollection<GenericInstanceTypeSignature> IAsyncOperation1Types => (IReadOnlyCollection<GenericInstanceTypeSignature>)_iasyncOperation1Types.Keys;

    /// <summary>
    /// Gets all <c>Windows.Foundation.IAsyncOperationWithProgress&lt;TResult, TProgress&gt;</c> types.
    /// </summary>
    public IReadOnlyCollection<GenericInstanceTypeSignature> IAsyncOperationWithProgress2Types => (IReadOnlyCollection<GenericInstanceTypeSignature>)_iasyncOperationWithProgress2Types.Keys;

    /// <summary>
    /// Gets all generic delegate types.
    /// </summary>
    public IReadOnlyCollection<GenericInstanceTypeSignature> GenericDelegateTypes => (IReadOnlyCollection<GenericInstanceTypeSignature>)_genericDelegateTypes.Keys;

    /// <summary>
    /// Gets all <see cref="KeyValuePair{TKey, TValue}"/> types.
    /// </summary>
    public IReadOnlyCollection<GenericInstanceTypeSignature> KeyValuePairTypes => (IReadOnlyCollection<GenericInstanceTypeSignature>)_keyValuePairTypes.Keys;

    /// <summary>
    /// Gets all user-defined types.
    /// </summary>
    public IReadOnlyCollection<TypeSignature> UserDefinedTypes => (IReadOnlyCollection<TypeSignature>)_userDefinedTypes.Keys;

    /// <summary>Gets receivers whose <c>IList&lt;string&gt;.IndexOf</c> maps to <c>List&lt;string&gt;.IndexOf</c>, allowing optimized search.</summary>
    public IReadOnlySet<TypeSignature> OptimizedListSearchTypes => _optimizedListSearchTypes;

    /// <summary>Gets receivers whose read-only count and indexer map to the standard <c>List&lt;string&gt;</c> implementations, allowing optimized search.</summary>
    public IReadOnlySet<TypeSignature> OptimizedReadOnlyListSearchTypes => _optimizedReadOnlyListSearchTypes;

    /// <summary>
    /// Gets the projected-base subclasses that retain opaque vtables and only need runtime class name metadata.
    /// </summary>
    public IReadOnlyCollection<TypeSignature> RuntimeClassNameOnlyTypes => (IReadOnlyCollection<TypeSignature>)_runtimeClassNameOnlyTypes.Keys;

    /// <summary>
    /// Gets all user-defined types and their vtable types.
    /// </summary>
    public IReadOnlyDictionary<TypeSignature, TypeSignatureEquatableSet> UserDefinedAndVtableTypes => _userDefinedTypes;

    /// <summary>
    /// Gets all user-defined vtable types (for each user-defined type).
    /// </summary>
    public IReadOnlyCollection<TypeSignatureEquatableSet> UserDefinedVtableTypes => (IReadOnlyCollection<TypeSignatureEquatableSet>)_userDefinedVtableTypes.Keys;

    /// <summary>
    /// Gets all SZ array types and their vtable types.
    /// </summary>
    public IReadOnlyDictionary<SzArrayTypeSignature, TypeSignatureEquatableSet> SzArrayAndVtableTypes => _szArrayTypes;

    /// <summary>
    /// Gets whether any of the loaded modules reference the WinRT runtime .dll version 2.
    /// </summary>
    public bool HasWinRTRuntimeDllVersion2References => _hasWinRTRuntimeDllVersion2References;

    /// <summary>Gets whether IID lookup metadata is required by compiled input references.</summary>
    public bool HasIidLookupReferences => _hasIidLookupReferences;

    /// <summary>
    /// Records an input reference to the IID lookup API.
    /// </summary>
    public void MarkIidLookupReferences()
    {
        ThrowIfReadOnly();

        _hasIidLookupReferences = true;
    }

    /// <summary>
    /// Rents an interface-set builder using this invocation's comparer.
    /// </summary>
    /// <returns>An empty builder.</returns>
    public TypeSignatureEquatableSet.Builder RentInterfaceSetBuilder()
    {
        return _interfaceSetBuilders.TryTake(out TypeSignatureEquatableSet.Builder? builder)
            ? builder
            : new TypeSignatureEquatableSet.Builder(SignatureComparer);
    }

    /// <summary>
    /// Returns an interface-set builder to the invocation-local pool.
    /// </summary>
    /// <param name="builder">The builder to return.</param>
    public void ReturnInterfaceSetBuilder(TypeSignatureEquatableSet.Builder builder)
    {
        builder.Clear();

        _interfaceSetBuilders.Add(builder);
    }

    /// <summary>
    /// Tracks a loaded module definition.
    /// </summary>
    /// <param name="path">The assembly path.</param>
    /// <param name="module">The loaded module.</param>
    public void TrackModule(string path, ModuleDefinition module)
    {
        ThrowIfReadOnly();

        _ = _modules.TryAdd(path, module);
    }

    /// <summary>
    /// Tracks the completed dispatch index before parallel member discovery begins.
    /// </summary>
    /// <param name="index">The read-only metadata index.</param>
    [MemberNotNull(nameof(_dispatchIndex))]
    public void TrackDispatchIndex(MethodDispatchIndex index)
    {
        ThrowIfReadOnly();

        _dispatchIndex = index;
    }

    /// <summary>Records a receiver verified to use <c>List&lt;string&gt;.IndexOf</c> before freezing discovery.</summary>
    /// <param name="type">The concrete receiver type.</param>
    public void TrackOptimizedListSearchType(TypeSignature type)
    {
        ThrowIfReadOnly();

        _ = _optimizedListSearchTypes.Add(type);
    }

    /// <summary>Records a receiver verified to use the standard <c>List&lt;string&gt;</c> read-only count and indexer implementations before freezing discovery.</summary>
    /// <param name="type">The concrete receiver type.</param>
    public void TrackOptimizedReadOnlyListSearchType(TypeSignature type)
    {
        ThrowIfReadOnly();

        _ = _optimizedReadOnlyListSearchTypes.Add(type);
    }

    /// <summary>
    /// Tracks the <c>WinRT.Sdk.Projection.dll</c> loaded module definition.
    /// </summary>
    /// <param name="module">The loaded module.</param>
    [MemberNotNull(nameof(_windowsRuntimeSdkProjectionModule))]
    public void TrackWindowsRuntimeSdkProjectionModule(ModuleDefinition module)
    {
        ThrowIfReadOnly();

        _windowsRuntimeSdkProjectionModule = module;
    }

    /// <summary>
    /// Tracks the <c>WinRT.Sdk.Xaml.Projection.dll</c> loaded module definition.
    /// </summary>
    /// <param name="module">The loaded module.</param>
    [MemberNotNull(nameof(_windowsRuntimeSdkXamlProjectionModule))]
    public void TrackWindowsRuntimeSdkXamlProjectionModule(ModuleDefinition module)
    {
        ThrowIfReadOnly();

        _windowsRuntimeSdkXamlProjectionModule = module;
    }

    /// <summary>
    /// Tracks the <c>WinRT.Projection.dll</c> loaded module definition.
    /// </summary>
    /// <param name="module">The loaded module.</param>
    [MemberNotNull(nameof(_windowsRuntimeProjectionModule))]
    public void TrackWindowsRuntimeProjectionModule(ModuleDefinition module)
    {
        ThrowIfReadOnly();

        _windowsRuntimeProjectionModule = module;
    }

    /// <summary>
    /// Tracks the <c>WinRT.Component.dll</c> loaded module definition.
    /// </summary>
    /// <param name="module">The loaded module.</param>
    [MemberNotNull(nameof(_windowsRuntimeComponentModule))]
    public void TrackWindowsRuntimeComponentModule(ModuleDefinition module)
    {
        ThrowIfReadOnly();

        _windowsRuntimeComponentModule = module;
    }

    /// <summary>
    /// Tracks a pair of runtime class names for the type hierarchy.
    /// </summary>
    /// <param name="runtimeClassName">The runtime class name to use as key.</param>
    /// <param name="baseRuntimeClassName">The runtime class name of the base type.</param>
    public void TrackTypeHierarchyEntry(string runtimeClassName, string baseRuntimeClassName)
    {
        ThrowIfReadOnly();

        _ = _typeHierarchyEntries.TryAdd(runtimeClassName, baseRuntimeClassName);
    }

    /// <summary>
    /// Tracks a <see cref="IEnumerator{T}"/> type.
    /// </summary>
    /// <param name="enumeratorType">The <see cref="IEnumerator{T}"/> type.</param>
    public void TrackIEnumerator1Type(GenericInstanceTypeSignature enumeratorType)
    {
        ThrowIfReadOnly();

        _ = _ienumerator1Types.TryAdd(enumeratorType, 0);
    }

    /// <summary>
    /// Tracks a <see cref="IEnumerable{T}"/> type.
    /// </summary>
    /// <param name="enumerableType">The <see cref="IEnumerable{T}"/> type.</param>
    public void TrackIEnumerable1Type(GenericInstanceTypeSignature enumerableType)
    {
        ThrowIfReadOnly();

        _ = _ienumerable1Types.TryAdd(enumerableType, 0);
    }

    /// <summary>
    /// Tracks a <see cref="IList{T}"/> type.
    /// </summary>
    /// <param name="listType">The <see cref="IList{T}"/> type.</param>
    public void TrackIList1Type(GenericInstanceTypeSignature listType)
    {
        ThrowIfReadOnly();

        _ = _ilist1Types.TryAdd(listType, 0);
    }

    /// <summary>
    /// Tracks a <see cref="IReadOnlyList{T}"/> type.
    /// </summary>
    /// <param name="listType">The <see cref="IReadOnlyList{T}"/> type.</param>
    public void TrackIReadOnlyList1Type(GenericInstanceTypeSignature listType)
    {
        ThrowIfReadOnly();

        _ = _ireadOnlyList1Types.TryAdd(listType, 0);
    }

    /// <summary>
    /// Tracks a <see cref="IDictionary{TKey, TValue}"/> type.
    /// </summary>
    /// <param name="dictionaryType">The <see cref="IDictionary{TKey, TValue}"/> type.</param>
    public void TrackIDictionary2Type(GenericInstanceTypeSignature dictionaryType)
    {
        ThrowIfReadOnly();

        _ = _idictionary2Types.TryAdd(dictionaryType, 0);
    }

    /// <summary>
    /// Tracks a <see cref="IReadOnlyDictionary{TKey, TValue}"/> type.
    /// </summary>
    /// <param name="dictionaryType">The <see cref="IReadOnlyDictionary{TKey, TValue}"/> type.</param>
    public void TrackIReadOnlyDictionary2Type(GenericInstanceTypeSignature dictionaryType)
    {
        ThrowIfReadOnly();

        _ = _ireadOnlyDictionary2Types.TryAdd(dictionaryType, 0);
    }

    /// <summary>
    /// Tracks a <c>Windows.Foundation.Collections.IObservableVector&lt;T&gt;</c> type.
    /// </summary>
    /// <param name="vectorType">The <c>Windows.Foundation.Collections.IObservableVector&lt;T&gt;</c> type.</param>
    public void TrackIObservableVector1Type(GenericInstanceTypeSignature vectorType)
    {
        ThrowIfReadOnly();

        _ = _iobservableVector1Types.TryAdd(vectorType, 0);
    }

    /// <summary>
    /// Tracks a <c>Windows.Foundation.Collections.IObservableMap&lt;K, V&gt;</c> type.
    /// </summary>
    /// <param name="mapType">The <c>Windows.Foundation.Collections.IObservableMap&lt;K, V&gt;</c> type.</param>
    public void TrackIObservableMap2Type(GenericInstanceTypeSignature mapType)
    {
        ThrowIfReadOnly();

        _ = _iobservableMap2Types.TryAdd(mapType, 0);
    }

    /// <summary>
    /// Tracks a <c>Windows.Foundation.Collections.IMapChangedEventArgs&lt;K&gt;</c> type.
    /// </summary>
    /// <param name="argsType">The <c>Windows.Foundation.Collections.IMapChangedEventArgs&lt;K&gt;</c> type.</param>
    public void TrackIMapChangedEventArgs1Type(GenericInstanceTypeSignature argsType)
    {
        ThrowIfReadOnly();

        _ = _imapChangedEventArgs1Types.TryAdd(argsType, 0);
    }

    /// <summary>
    /// Tracks a <c>Windows.Foundation.IAsyncActionWithProgress&lt;TProgress&gt;</c> type.
    /// </summary>
    /// <param name="actionType">The <c>Windows.Foundation.IAsyncActionWithProgress&lt;TProgress&gt;</c> type.</param>
    public void TrackIAsyncActionWithProgress1Type(GenericInstanceTypeSignature actionType)
    {
        ThrowIfReadOnly();

        _ = _iasyncActionWithProgress1Types.TryAdd(actionType, 0);
    }

    /// <summary>
    /// Tracks a <c>Windows.Foundation.IAsyncOperation&lt;TResult&gt;</c> type.
    /// </summary>
    /// <param name="operationType">The <c>Windows.Foundation.IAsyncOperation&lt;TResult&gt;</c> type.</param>
    public void TrackIAsyncOperation1Type(GenericInstanceTypeSignature operationType)
    {
        ThrowIfReadOnly();

        _ = _iasyncOperation1Types.TryAdd(operationType, 0);
    }

    /// <summary>
    /// Tracks a <c>Windows.Foundation.IAsyncOperationWithProgress&lt;TResult, TProgress&gt;</c> type.
    /// </summary>
    /// <param name="operationType">The <c>Windows.Foundation.IAsyncOperationWithProgress&lt;TResult, TProgress&gt;</c> type.</param>
    public void TrackIAsyncOperationWithProgress2Type(GenericInstanceTypeSignature operationType)
    {
        ThrowIfReadOnly();

        _ = _iasyncOperationWithProgress2Types.TryAdd(operationType, 0);
    }

    /// <summary>
    /// Tracks a generic delegate type.
    /// </summary>
    /// <param name="delegateType">The delegate type.</param>
    public void TrackGenericDelegateType(GenericInstanceTypeSignature delegateType)
    {
        ThrowIfReadOnly();

        _ = _genericDelegateTypes.TryAdd(delegateType, 0);
    }

    /// <summary>
    /// Tracks a <see cref="KeyValuePair{TKey, TValue}"/> type.
    /// </summary>
    /// <param name="keyValuePairType">The <see cref="KeyValuePair{TKey, TValue}"/> type.</param>
    public void TrackKeyValuePairType(GenericInstanceTypeSignature keyValuePairType)
    {
        ThrowIfReadOnly();

        _ = _keyValuePairTypes.TryAdd(keyValuePairType, 0);
    }

    /// <summary>
    /// Tries to mark a user-defined type as having been seen the first time,
    /// and indicating that it's in the process of being processed.
    /// </summary>
    /// <param name="userDefinedType">The user-defined type.</param>
    /// <returns>Whether this was the first time that <paramref name="userDefinedType"/> was seen.</returns>
    public bool TryMarkUserDefinedType(TypeSignature userDefinedType)
    {
        return _markedUserDefinedTypes.TryAdd(userDefinedType, 0);
    }

    /// <summary>
    /// Tries to mark an SZ array type as having been seen the first time,
    /// and indicating that it's in the process of being processed.
    /// </summary>
    /// <param name="arrayType">The SZ array type.</param>
    /// <returns>Whether this was the first time that <paramref name="arrayType"/> was seen.</returns>
    public bool TryMarkSzArrayType(SzArrayTypeSignature arrayType)
    {
        return _markedSzArrayTypes.TryAdd(arrayType, 0);
    }

    /// <summary>
    /// Tries to mark a constructed generic Windows Runtime interface type as having been seen the first time,
    /// and indicating that it's in the process of being processed.
    /// </summary>
    /// <param name="interfaceType">The constructed generic Windows Runtime interface type.</param>
    /// <returns>Whether this was the first time that <paramref name="interfaceType"/> was seen.</returns>
    public bool TryMarkWindowsRuntimeGenericInterfaceTypeInstance(GenericInstanceTypeSignature interfaceType)
    {
        return _markedWindowsRuntimeGenericInterfaceTypeInstances.TryAdd(interfaceType, 0);
    }

    /// <summary>
    /// Tracks a user-defined type.
    /// </summary>
    /// <param name="userDefinedType">The user-defined type.</param>
    /// <param name="vtableTypes">The vtable types for <paramref name="userDefinedType"/>.</param>
    public void TrackUserDefinedType(TypeSignature userDefinedType, TypeSignatureEquatableSet vtableTypes)
    {
        ThrowIfReadOnly();

        // We want to de-duplicate all vtables across all user-defined types we need to generate CCW code for.
        // This is because a significant portion of these vtables will be identical (it will be the case for
        // all user-defined types that implement the same set of projected Windows Runtime interfaces). So here
        // we first add this set to our map, and reuse the cached instance for this set (if it exists) later.
        TypeSignatureEquatableSet cachedVtableTypes = _userDefinedVtableTypes.GetOrAdd(vtableTypes, vtableTypes);

        _ = _userDefinedTypes.TryAdd(userDefinedType, cachedVtableTypes);
    }

    /// <summary>
    /// Tracks a projected-base subclass that needs a runtime class name but no generated vtables.
    /// </summary>
    /// <param name="type">The subclass to track.</param>
    public void TrackRuntimeClassNameOnlyType(TypeSignature type)
    {
        ThrowIfReadOnly();

        _ = _runtimeClassNameOnlyTypes.TryAdd(type, 0);
    }

    /// <summary>
    /// Tracks an SZ array type.
    /// </summary>
    /// <param name="arrayType">The SZ array type.</param>
    /// <param name="vtableTypes">The vtable types for <paramref name="arrayType"/>.</param>
    public void TrackSzArrayType(SzArrayTypeSignature arrayType, TypeSignatureEquatableSet vtableTypes)
    {
        ThrowIfReadOnly();

        _ = _szArrayTypes.TryAdd(arrayType, vtableTypes);
    }

    /// <summary>
    /// Tracks a type that failed resolution.
    /// </summary>
    /// <param name="failedType">The type that failed resolution.</param>
    /// <param name="module">The module in which the type resolution was attempted.</param>
    /// <returns>Whether this is the first time this type failed resolution.</returns>
    public bool TrackFailedResolutionType(TypeSignature failedType, ModuleDefinition module)
    {
        ThrowIfReadOnly();

        return _failedResolutionTypes.TryAdd((failedType, module), 0);
    }

    /// <summary>
    /// Marks the current state as readonly.
    /// </summary>
    public void MakeReadOnly()
    {
        _isReadOnly = true;
    }

    /// <summary>
    /// Marks the state as having references to the WinRT runtime .dll version 2.
    /// </summary>
    public void MarkWinRTRuntimeDllVersion2References()
    {
        ThrowIfReadOnly();

        _hasWinRTRuntimeDllVersion2References = true;
    }

    /// <summary>
    /// Throws if <see cref="MakeReadOnly"/> was called.
    /// </summary>
    private void ThrowIfReadOnly()
    {
        if (_isReadOnly)
        {
            throw WellKnownInteropExceptions.DiscoveryStateChangeAfterMakeReadOnlyError();
        }
    }
}
