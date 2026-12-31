// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System;
using System.Runtime.CompilerServices;
using System.Threading;

namespace WindowsRuntime.InteropServices;

/// <summary>
/// A managed, low-level wrapper for a native Windows Runtime object.
/// </summary>
[WindowsRuntimeManagedOnlyType]
[WindowsRuntimeImplementationOnlyMember]
public abstract unsafe partial class WindowsRuntimeObjectReference : IDisposable
{
    /// <summary>
    /// The amount of GC pressure to add for every <see cref="WindowsRuntimeObjectReference"/> instance with <see cref="CreateObjectReferenceFlags.HasMemoryPressure"/> set.
    /// </summary>
    private const long GCPressureBaseInBytes = 1000;

    /// <summary>
    /// The COM pointer wrapped by the current instance.
    /// </summary>
    /// <seealso cref="IInspectableVftbl"/>
    private readonly void* _thisPtr;

    /// <summary>
    /// The reference tracker pointer to manage the lifecycle of the wrapped COM object, if available.
    /// </summary>
    /// <seealso cref="IReferenceTrackerVftbl"/>
    private readonly void* _referenceTrackerPtr;

    /// <summary>
    /// A mask that indicates the state of the current object.
    /// The mask uses the following schema:
    /// <list type="bullet">
    ///     <item>[0, 30]: the number of existing reference tracking leases.</item>
    ///     <item>[31]: whether or not <see cref="IDisposable.Dispose"/> has been called.</item>
    /// </list>
    /// </summary>
    /// <remarks>
    /// Because this counts the additional "managed" references that are alive, the starting
    /// value is 0. That is, there is no additional reference count to increment upon object
    /// creation. This count just indicates how many active callers exist across all stacks.
    /// </remarks>
    private volatile int _referenceTrackingMask;

    /// <summary>
    /// The creation flags to control the lifecycle of the current <see cref="WindowsRuntimeObjectReference"/> instance.
    /// </summary>
    /// <remarks>
    /// This field is only ever mutated to set <see cref="CreateObjectReferenceFlags.IsDisconnected"/> (see <see cref="MarkDisconnected"/>).
    /// </remarks>
    private CreateObjectReferenceFlags _flags;

    /// <summary>
    /// Creates a new <see cref="WindowsRuntimeObjectReference"/> instance with the specified parameters.
    /// </summary>
    /// <param name="thisPtr"><inheritdoc cref="_thisPtr" path="/summary/node()"/></param>
    /// <param name="referenceTrackerPtr"><inheritdoc cref="_referenceTrackerPtr" path="/summary/node()"/></param>
    /// <param name="flags"><inheritdoc cref="_flags" path="/summary/node()"/></param>
    private protected WindowsRuntimeObjectReference(
        void* thisPtr,
        void* referenceTrackerPtr,
        CreateObjectReferenceFlags flags = CreateObjectReferenceFlags.None)
    {
        ArgumentNullException.ThrowIfNull(thisPtr);

        _thisPtr = thisPtr;
        _referenceTrackerPtr = referenceTrackerPtr;
        _flags = flags;

        // Creating an RCW causes native memory to be held onto by a managed object, which the .NET GC is not
        // aware of. To account for this, we manually add memory pressure, to give the GC a hint about this
        // additional memory it can't see. We only do this for the primary object reference of each RCW, as all
        // the ones for additional interfaces are just holding onto the same native object. Object references
        // that are not tied to an RCW (eg. activation factories) don't add any memory pressure either. The same
        // instance is also responsible for removing the memory pressure (see 'NativeDisposeUnsafe').
        if (WindowsRuntimeFeatureSwitches.EnableBaseGCPressure && HasMemoryPressure)
        {
            GC.AddMemoryPressure(GCPressureBaseInBytes);
        }
    }

    /// <summary>
    /// Gets whether the underlying COM object is free-threaded (ie. it has no associated context).
    /// </summary>
    public bool IsFreeThreaded
    {
        // This optimization is somewhat similar to what we could do if we made 'IsFreeThreaded' an abstract
        // property and then implemented it in both derived types. However, that would rely on guarded
        // devirtualization to produce the same code, and it might not always kick in in exactly the same
        // way. Because all derived types are defined in this assembly, we can just hardcode this instead.
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => GetType() == typeof(FreeThreadedObjectReference);
    }

    /// <summary>
    /// Gets a value indicating whether the underlying COM object lives in the current thread context.
    /// </summary>
    /// <remarks>
    /// This value will always be <see langword="true"/> if <see cref="IsFreeThreaded"/> is also <see langword="true"/>.
    /// </remarks>
    public bool IsInCurrentContext
    {
        // Use an internal method to check for this, so we can easily change the implementation in the
        // future, if we need to, without having to worry about binary and source compatibility here.
        // This also allows us to do the same optimization we do for 'IsFreeThreaded'
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => GetType() == typeof(FreeThreadedObjectReference) || DerivedIsInCurrentContext();
    }

    /// <summary>
    /// Gets whether <see cref="CreateObjectReferenceFlags.IsDisconnected"/> is set for the current object reference (see <see cref="MarkDisconnected"/>).
    /// </summary>
    internal bool IsDisconnected
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => _flags.HasFlag(CreateObjectReferenceFlags.IsDisconnected);
    }

    /// <summary>
    /// Gets whether <see cref="CreateObjectReferenceFlags.IsAggregated"/> is set for the current object reference.
    /// </summary>
    internal bool IsAggregated
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => _flags.HasFlag(CreateObjectReferenceFlags.IsAggregated);
    }

    /// <summary>
    /// Gets whether <see cref="CreateObjectReferenceFlags.PreventReleaseOnDispose"/> is set for the current object reference.
    /// </summary>
    internal bool PreventReleaseOnDispose
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => _flags.HasFlag(CreateObjectReferenceFlags.PreventReleaseOnDispose);
    }

    /// <summary>
    /// Gets whether <see cref="CreateObjectReferenceFlags.PreventReleaseFromTrackerSourceOnDispose"/> is set for the current object reference.
    /// </summary>
    internal bool PreventReleaseFromTrackerSourceOnDispose
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => _flags.HasFlag(CreateObjectReferenceFlags.PreventReleaseFromTrackerSourceOnDispose);
    }

    /// <summary>
    /// Gets whether <see cref="CreateObjectReferenceFlags.HasMemoryPressure"/> is set for the current object reference.
    /// </summary>
    private bool HasMemoryPressure
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => _flags.HasFlag(CreateObjectReferenceFlags.HasMemoryPressure);
    }

    /// <summary>
    /// Copies a selection of flags from the current instance.
    /// </summary>
    /// <param name="requestedFlags">The flags to copy.</param>
    /// <returns>The requested flags.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal CreateObjectReferenceFlags CopyFlags(CreateObjectReferenceFlags requestedFlags)
    {
        return _flags & requestedFlags;
    }

    /// <summary>
    /// Marks the current object reference as disconnected from its server (eg. because the server process died).
    /// </summary>
    /// <remarks>
    /// This may be called on any object reference, but the flag is only consumed by <see cref="GetActivationFactory(ref WindowsRuntimeObjectReference?, string, in Guid)"/>:
    /// cached activation factories marked as disconnected are not reused, and a new activation factory is resolved the next time they are accessed.
    /// </remarks>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal void MarkDisconnected()
    {
        _ = Interlocked.Or(
            location1: ref Unsafe.As<CreateObjectReferenceFlags, int>(ref _flags),
            value: (int)CreateObjectReferenceFlags.IsDisconnected);
    }

    /// <summary>
    /// Gets the value to return from <see cref="IsInCurrentContext"/> for the current instance.
    /// </summary>
    /// <returns>The value to return from <see cref="IsInCurrentContext"/>.</returns>
    private protected abstract bool DerivedIsInCurrentContext();
}
