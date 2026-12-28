// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System;
using System.Diagnostics.Tracing;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;

namespace GCPressure;

/// <summary>
/// Measures the total GC memory pressure being added and removed by the current process.
/// </summary>
internal abstract class MemoryPressureMonitor
{
    /// <summary>
    /// Creates the right <see cref="MemoryPressureMonitor"/> for the current runtime.
    /// </summary>
    public static MemoryPressureMonitor Create()
    {
        // 'RuntimeFeature.IsDynamicCodeCompiled' can't be used, as it's also 'false' on CoreCLR when 'PublishAot' is set.
        // This property is always set by the host for CoreCLR instead, and it's never available with Native AOT.
        return AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") is not null
            ? new CoreClrMonitor()
            : new NativeAotMonitor();
    }

    /// <summary>
    /// Gets whether measurements are only reliable if there are no gen2 GCs while multiple threads are adding memory pressure.
    /// </summary>
    public abstract bool IsAffectedByConcurrentCollections { get; }

    /// <summary>
    /// Resets the measured values.
    /// </summary>
    public abstract void Reset();

    /// <summary>
    /// Gets the total number of bytes added and removed since the last call to <see cref="Reset"/>.
    /// </summary>
    public abstract (long Added, long Removed) Read();

    /// <summary>
    /// A <see cref="MemoryPressureMonitor"/> implementation for CoreCLR, using the events from the runtime.
    /// </summary>
    private sealed class CoreClrMonitor : MemoryPressureMonitor
    {
        private readonly Listener _listener = new();
        private (long Added, long Removed) _baseline;

        /// <inheritdoc/>
        public override bool IsAffectedByConcurrentCollections => false;

        /// <inheritdoc/>
        public override void Reset()
        {
            _baseline = _listener.ReadTotals();
        }

        /// <inheritdoc/>
        public override (long Added, long Removed) Read()
        {
            (long added, long removed) = _listener.ReadTotals();

            return (added - _baseline.Added, removed - _baseline.Removed);
        }

        private sealed class Listener : EventListener
        {
            private readonly ManualResetEventSlim _fence = new();
            private long _added;
            private long _removed;
            private long _fenceCollectionCount = long.MaxValue;
            private (long Added, long Removed) _totals;

            public (long Added, long Removed) ReadTotals()
            {
                // Runtime events are delivered in order, but asynchronously. Trigger a GC, so that its start event can be
                // used as a fence: all events from before this point have been delivered by the time that one is received.
                _fence.Reset();

                Volatile.Write(ref _fenceCollectionCount, GC.CollectionCount(0) + 1);

                GC.Collect(0, GCCollectionMode.Forced, blocking: true);

                if (!_fence.Wait(TimeSpan.FromSeconds(60)))
                {
                    throw new TimeoutException("The GC events from the runtime were not received.");
                }

                return _totals;
            }

            /// <inheritdoc/>
            protected override void OnEventSourceCreated(EventSource eventSource)
            {
                if (eventSource.Name == "Microsoft-Windows-DotNETRuntime")
                {
                    const EventKeywords gcKeyword = (EventKeywords)0x1;

                    EnableEvents(eventSource, EventLevel.Verbose, gcKeyword);
                }
            }

            /// <inheritdoc/>
            protected override void OnEventWritten(EventWrittenEventArgs eventData)
            {
                const int gcStart = 1;
                const int increaseMemoryPressure = 200;
                const int decreaseMemoryPressure = 201;

                switch (eventData.EventId)
                {
                    // CoreCLR also adds memory pressure for each 'Thread' object (for its native size), so ignore those events.
                    // All the amounts used by CsWinRT are multiples of the base one, which is not the case for that size.
                    case increaseMemoryPressure or decreaseMemoryPressure when Convert.ToInt64(eventData.Payload[0]) % 1000 != 0:
                        break;
                    case increaseMemoryPressure:
                        _added += Convert.ToInt64(eventData.Payload[0]);
                        break;
                    case decreaseMemoryPressure:
                        _removed += Convert.ToInt64(eventData.Payload[0]);
                        break;
                    case gcStart when Convert.ToInt64(eventData.Payload[0]) >= Volatile.Read(ref _fenceCollectionCount):
                        Volatile.Write(ref _fenceCollectionCount, long.MaxValue);
                        _totals = (_added, _removed);
                        _fence.Set();
                        break;
                }
            }
        }
    }

    /// <summary>
    /// A <see cref="MemoryPressureMonitor"/> implementation for Native AOT, using the private counters from the runtime.
    /// </summary>
    /// <remarks>
    /// Native AOT doesn't raise any events for memory pressure. The counters are split in 4 slots, and the runtime moves on to
    /// the next one (clearing it) when memory pressure changes after a gen2 GC. Clearing all of them upfront means that their
    /// sum is the total since that point, as long as there aren't more than 3 gen2 GCs between resetting and reading them.
    /// </remarks>
    private sealed class NativeAotMonitor : MemoryPressureMonitor
    {
        private int _collectionCount;

        /// <inheritdoc/>
        public override bool IsAffectedByConcurrentCollections => true;

        /// <inheritdoc/>
        public override void Reset()
        {
            _collectionCount = GC.CollectionCount(2);

            Array.Clear(GetAddPressure(null));
            Array.Clear(GetRemovePressure(null));
        }

        /// <inheritdoc/>
        public override (long Added, long Removed) Read()
        {
            if (GC.CollectionCount(2) - _collectionCount > 3)
            {
                throw new InvalidOperationException("There were too many gen2 GCs to be able to measure the memory pressure.");
            }

            return (GetAddPressure(null).Sum(), GetRemovePressure(null).Sum());
        }

        [UnsafeAccessor(UnsafeAccessorKind.StaticField, Name = "s_addPressure")]
        private static extern ref long[] GetAddPressure([UnsafeAccessorType("System.GC, System.Private.CoreLib")] object _);

        [UnsafeAccessor(UnsafeAccessorKind.StaticField, Name = "s_removePressure")]
        private static extern ref long[] GetRemovePressure([UnsafeAccessorType("System.GC, System.Private.CoreLib")] object _);
    }
}
