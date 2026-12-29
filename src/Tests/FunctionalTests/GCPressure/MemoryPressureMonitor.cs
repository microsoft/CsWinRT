// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System;
using System.Diagnostics.Tracing;
using System.Threading;

namespace GCPressure;

/// <summary>
/// Measures the total GC memory pressure being added and removed by the current process, using the events from the runtime.
/// </summary>
/// <remarks>
/// This is only supported on CoreCLR, as Native AOT doesn't raise any events for memory pressure.
/// </remarks>
internal sealed class MemoryPressureMonitor : EventListener
{
    private readonly ManualResetEventSlim _fence = new();
    private long _added;
    private long _removed;
    private long _fenceCollectionCount = long.MaxValue;
    private (long Added, long Removed) _totals;
    private (long Added, long Removed) _baseline;

    /// <summary>
    /// Gets whether memory pressure can be measured on the current runtime.
    /// </summary>
    /// <remarks>
    /// <see cref="System.Runtime.CompilerServices.RuntimeFeature.IsDynamicCodeCompiled"/> can't be used, as it's also <see langword="false"/> on
    /// CoreCLR when <c>PublishAot</c> is set. This property is always set by the host for CoreCLR instead, and it's never available with Native AOT.
    /// </remarks>
    public static bool IsSupported => AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") is not null;

    /// <summary>
    /// Resets the measured values.
    /// </summary>
    public void Reset()
    {
        _baseline = ReadTotals();
    }

    /// <summary>
    /// Gets the total number of bytes added and removed since the last call to <see cref="Reset"/>.
    /// </summary>
    public (long Added, long Removed) Read()
    {
        (long added, long removed) = ReadTotals();

        return (added - _baseline.Added, removed - _baseline.Removed);
    }

    private (long Added, long Removed) ReadTotals()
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
