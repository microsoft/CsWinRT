// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using WindowsRuntime.InteropServices.Marshalling;

namespace WindowsRuntime.InteropServices;

/// <summary>
/// Extensions for the <see cref="IListAdapter{T}"/> type.
/// </summary>
[WindowsRuntimeImplementationOnlyMember]
public static class IListAdapterExtensions
{
    // Note: the 'GetMany' extensions in this file match the ones in 'IReadOnlyListAdapterExtensions'.
    // They can't be shared because they target a different interface, and sharing code for both would
    // require some additional abstraction on top which would in turn increase overhead. To avoid that,
    // we just keep a separate version of the code here. Any changes should be kept in sync between them.

    /// <summary>Searches contiguous string storage using Windows Runtime string comparison.</summary>
    /// <param name="items">The string references to search.</param>
    /// <param name="value">The characters of the item to find.</param>
    /// <param name="index">The first matching index, or zero when no item matches.</param>
    /// <returns>Whether a matching item was found.</returns>
    /// <remarks>Null elements compare as empty Windows Runtime strings.</remarks>
    private static bool IndexOfSpan(ReadOnlySpan<string> items, ReadOnlySpan<char> value, out uint index)
    {
        for (int i = 0; i < items.Length; i++)
        {
            if (items[i].SequenceEqual(value))
            {
                index = (uint)i;

                return true;
            }
        }

        index = 0;

        return false;
    }

    extension(IListAdapter<string>)
    {
        /// <inheritdoc cref="IListAdapter{T}.IndexOf"/>
        /// <remarks>
        /// This overload searches the array storage without materializing the query string.
        /// </remarks>
        public static bool IndexOf(string[] list, ReadOnlySpan<char> value, out uint index)
        {
            return IndexOfSpan(list.AsSpan(), value, out index);
        }

        /// <inheritdoc cref="IListAdapter{T}.IndexOf"/>
        /// <remarks>
        /// For mutable vectors, the interop generator requires the standard <see cref="List{T}.IndexOf(T)"/>
        /// interface implementation. For read-only views, it instead requires the standard read-only count and indexer implementations.
        /// </remarks>
        public static bool IndexOf(List<string> list, ReadOnlySpan<char> value, out uint index)
        {
            return IndexOfSpan(CollectionsMarshal.AsSpan(list), value, out index);
        }

        /// <summary>
        /// Retrieves multiple items from the vector view beginning at the given index.
        /// </summary>
        /// <param name="list">The wrapped <see cref="IList{T}"/> instance.</param>
        /// <param name="startIndex">The zero-based index to start at.</param>
        /// <param name="itemsSize">The length of <paramref name="items"/>.</param>
        /// <param name="items">The target items to write.</param>
        /// <returns>The number of items that were retrieved. This value can be less than the size of <paramref name="items"/> if the end of the list is reached.</returns>
        /// <see href="https://learn.microsoft.com/uwp/api/windows.foundation.collections.ivector-1.getmany"/>
        public static unsafe uint GetMany(IList<string> list, uint startIndex, uint itemsSize, HSTRING* items)
        {
            int count = list.Count;

            // See notes in 'GetMany' for 'IReadOnlyList<string>' in 'IReadOnlyListAdapterExtensions'
            if (startIndex == count)
            {
                return 0;
            }

            ArgumentOutOfRangeException.ThrowIfIndexLargerThanMaxValue(startIndex, count);

            // Zero-size arrays are supported, we just stop immediately
            if (itemsSize == 0)
            {
                return 0;
            }

            ArgumentNullException.ThrowIfNull(items);

            int itemCount = int.Min((int)itemsSize, count - (int)startIndex);
            int i = 0;

            try
            {
                for (; i < itemCount; i++)
                {
                    items[i] = HStringMarshaller.ConvertToUnmanaged(list[i + (int)startIndex]);
                }
            }
            catch
            {
                for (int j = 0; j < i; j++)
                {
                    HStringMarshaller.Free(items[j]);
                }

                throw;
            }

            return (uint)itemCount;
        }
    }

    extension(IListAdapter<object>)
    {
        /// <inheritdoc cref="GetMany(IList{string}, uint, uint, void**)"/>
        public static unsafe uint GetMany(IList<object> list, uint startIndex, uint itemsSize, void** items)
        {
            int count = list.Count;

            if (startIndex == count)
            {
                return 0;
            }

            ArgumentOutOfRangeException.ThrowIfIndexLargerThanMaxValue(startIndex, count);

            if (itemsSize == 0)
            {
                return 0;
            }

            ArgumentNullException.ThrowIfNull(items);

            int itemCount = int.Min((int)itemsSize, count - (int)startIndex);
            int i = 0;

            try
            {
                for (; i < itemCount; i++)
                {
                    items[i] = WindowsRuntimeObjectMarshaller.ConvertToUnmanaged(list[i + (int)startIndex]).DetachThisPtrUnsafe();
                }
            }
            catch
            {
                for (int j = 0; j < i; j++)
                {
                    WindowsRuntimeUnknownMarshaller.Free(items[j]);
                }

                throw;
            }

            return (uint)itemCount;
        }
    }

    extension(IListAdapter<Exception>)
    {
        /// <inheritdoc cref="GetMany(IList{string}, uint, uint, void**)"/>
        public static unsafe uint GetMany(IList<Exception> list, uint startIndex, uint itemsSize, ABI.System.Exception* items)
        {
            int count = list.Count;

            if (startIndex == count)
            {
                return 0;
            }

            ArgumentOutOfRangeException.ThrowIfIndexLargerThanMaxValue(startIndex, count);

            if (itemsSize == 0)
            {
                return 0;
            }

            ArgumentNullException.ThrowIfNull(items);

            int itemCount = int.Min((int)itemsSize, count - (int)startIndex);

            for (int i = 0; i < itemCount; i++)
            {
                items[i] = ABI.System.ExceptionMarshaller.ConvertToUnmanaged(list[i + (int)startIndex]);
            }

            return (uint)itemCount;
        }
    }

    extension(IListAdapter<Type>)
    {
        /// <inheritdoc cref="GetMany(IList{string}, uint, uint, void**)"/>
        public static unsafe uint GetMany(IList<Type> list, uint startIndex, uint itemsSize, ABI.System.Type* items)
        {
            int count = list.Count;

            if (startIndex == count)
            {
                return 0;
            }

            ArgumentOutOfRangeException.ThrowIfIndexLargerThanMaxValue(startIndex, count);

            if (itemsSize == 0)
            {
                return 0;
            }

            ArgumentNullException.ThrowIfNull(items);

            int itemCount = int.Min((int)itemsSize, count - (int)startIndex);
            int i = 0;

            try
            {
                // Same as with 'string' above, but with the 'Type' marshaller
                for (; i < itemCount; i++)
                {
                    items[i] = ABI.System.TypeMarshaller.ConvertToUnmanaged(list[i + (int)startIndex]);
                }
            }
            catch
            {
                // Make sure to dispose all marshalled values so far (this shouldn't ever throw)
                for (int j = 0; j < i; j++)
                {
                    ABI.System.TypeMarshaller.Dispose(items[j]);
                }

                throw;
            }

            return (uint)itemCount;
        }
    }
}

/// <summary>
/// Extensions for the <see cref="IListAdapter{T}"/> type for blittable value types.
/// </summary>
[WindowsRuntimeImplementationOnlyMember]
public static class IListAdapterBlittableValueTypeExtensions
{
    extension<T>(IListAdapter<T>)
        where T : unmanaged
    {
        /// <inheritdoc cref="IListAdapterExtensions.GetMany(IList{string}, uint, uint, void**)"/>
        public static unsafe uint GetMany(IList<T> list, uint startIndex, uint itemsSize, T* items)
        {
            int count = list.Count;

            if (startIndex == count)
            {
                return 0;
            }

            ArgumentOutOfRangeException.ThrowIfIndexLargerThanMaxValue(startIndex, count);

            if (itemsSize == 0)
            {
                return 0;
            }

            ArgumentNullException.ThrowIfNull(items);

            int itemCount = int.Min((int)itemsSize, count - (int)startIndex);

            Span<T> destination = new(items, itemCount);

            // Blittable items can be copied in bulk when the wrapped list is one of the well known
            // implementations we can get a span from, which avoids an interface call per element.
            if (list is T[] array)
            {
                array.AsSpan((int)startIndex, itemCount).CopyTo(destination);

                return (uint)itemCount;
            }

            if (list is List<T> concreteList)
            {
                CollectionsMarshal.AsSpan(concreteList).Slice((int)startIndex, itemCount).CopyTo(destination);

                return (uint)itemCount;
            }

            for (int i = 0; i < itemCount; i++)
            {
                items[i] = list[i + (int)startIndex];
            }

            return (uint)itemCount;
        }
    }
}

/// <summary>
/// Extensions for the <see cref="IListAdapter{T}"/> type for unmanaged value types.
/// </summary>
[WindowsRuntimeImplementationOnlyMember]
public static class IListAdapterUnmanagedValueTypeExtensions
{
    extension<T, TAbi>(IListAdapter<T>)
        where T : unmanaged
        where TAbi : unmanaged
    {
        /// <inheritdoc cref="IListAdapterExtensions.GetMany(IList{string}, uint, uint, void**)"/>
        public static unsafe uint GetMany<TElementMarshaller>(IList<T> list, uint startIndex, uint itemsSize, TAbi* items)
            where TElementMarshaller : IWindowsRuntimeUnmanagedValueTypeElementMarshaller<T, TAbi>
        {
            int count = list.Count;

            if (startIndex == count)
            {
                return 0;
            }

            ArgumentOutOfRangeException.ThrowIfIndexLargerThanMaxValue(startIndex, count);

            if (itemsSize == 0)
            {
                return 0;
            }

            ArgumentNullException.ThrowIfNull(items);

            int itemCount = int.Min((int)itemsSize, count - (int)startIndex);

            for (int i = 0; i < itemCount; i++)
            {
                items[i] = TElementMarshaller.ConvertToUnmanaged(list[i + (int)startIndex]);
            }

            return (uint)itemCount;
        }
    }
}

/// <summary>
/// Extensions for the <see cref="IListAdapter{T}"/> type for managed value types.
/// </summary>
[WindowsRuntimeImplementationOnlyMember]
public static class IListAdapterManagedValueTypeExtensions
{
    extension<T, TAbi>(IListAdapter<T>)
        where T : struct
        where TAbi : unmanaged
    {
        /// <inheritdoc cref="IListAdapterExtensions.GetMany(IList{string}, uint, uint, void**)"/>
        public static unsafe uint GetMany<TElementMarshaller>(IList<T> list, uint startIndex, uint itemsSize, TAbi* items)
            where TElementMarshaller : IWindowsRuntimeManagedValueTypeElementMarshaller<T, TAbi>
        {
            int count = list.Count;

            if (startIndex == count)
            {
                return 0;
            }

            ArgumentOutOfRangeException.ThrowIfIndexLargerThanMaxValue(startIndex, count);

            if (itemsSize == 0)
            {
                return 0;
            }

            ArgumentNullException.ThrowIfNull(items);

            int itemCount = int.Min((int)itemsSize, count - (int)startIndex);
            int i = 0;

            try
            {
                // Same as with 'string' above, but with the provided marshaller
                for (; i < itemCount; i++)
                {
                    items[i] = TElementMarshaller.ConvertToUnmanaged(list[i + (int)startIndex]);
                }
            }
            catch
            {
                // Make sure to dispose all marshalled values so far (this shouldn't ever throw)
                for (int j = 0; j < i; j++)
                {
                    TElementMarshaller.Dispose(items[j]);
                }

                throw;
            }

            return (uint)itemCount;
        }
    }
}

/// <summary>
/// Extensions for the <see cref="IListAdapter{T}"/> type for <see cref="KeyValuePair{TKey, TValue}"/> types.
/// </summary>
[WindowsRuntimeImplementationOnlyMember]
public static class IListAdapterKeyValuePairTypeExtensions
{
    extension<TKey, TValue>(IListAdapter<KeyValuePair<TKey, TValue>>)
    {
        /// <inheritdoc cref="IListAdapterExtensions.GetMany(IList{string}, uint, uint, void**)"/>
        public static unsafe uint GetMany<TElementMarshaller>(IList<KeyValuePair<TKey, TValue>> list, uint startIndex, uint itemsSize, void** items)
            where TElementMarshaller : IWindowsRuntimeKeyValuePairTypeElementMarshaller<TKey, TValue>
        {
            int count = list.Count;

            if (startIndex == count)
            {
                return 0;
            }

            ArgumentOutOfRangeException.ThrowIfIndexLargerThanMaxValue(startIndex, count);

            if (itemsSize == 0)
            {
                return 0;
            }

            ArgumentNullException.ThrowIfNull(items);

            int itemCount = int.Min((int)itemsSize, count - (int)startIndex);
            int i = 0;

            try
            {
                // Same as with 'string' above, but with the provided marshaller
                for (; i < itemCount; i++)
                {
                    items[i] = TElementMarshaller.ConvertToUnmanaged(list[i + (int)startIndex]).DetachThisPtrUnsafe();
                }
            }
            catch
            {
                // Make sure to release all marshalled values so far (this shouldn't ever throw)
                for (int j = 0; j < i; j++)
                {
                    WindowsRuntimeUnknownMarshaller.Free(items[j]);
                }

                throw;
            }

            return (uint)itemCount;
        }
    }
}

/// <summary>
/// Extensions for the <see cref="IListAdapter{T}"/> type for <see cref="Nullable{T}"/> types.
/// </summary>
[WindowsRuntimeImplementationOnlyMember]
public static class IListAdapterNullableTypeExtensions
{
    extension<T>(IListAdapter<T?>)
        where T : struct
    {
        /// <inheritdoc cref="IListAdapterExtensions.GetMany(IList{string}, uint, uint, void**)"/>
        public static unsafe uint GetMany<TElementMarshaller>(IList<T?> list, uint startIndex, uint itemsSize, void** items)
            where TElementMarshaller : IWindowsRuntimeNullableTypeElementMarshaller<T>
        {
            int count = list.Count;

            if (startIndex == count)
            {
                return 0;
            }

            ArgumentOutOfRangeException.ThrowIfIndexLargerThanMaxValue(startIndex, count);

            if (itemsSize == 0)
            {
                return 0;
            }

            ArgumentNullException.ThrowIfNull(items);

            int itemCount = int.Min((int)itemsSize, count - (int)startIndex);
            int i = 0;

            try
            {
                // Same as with 'string' above, but with the provided marshaller
                for (; i < itemCount; i++)
                {
                    items[i] = TElementMarshaller.ConvertToUnmanaged(list[i + (int)startIndex]).DetachThisPtrUnsafe();
                }
            }
            catch
            {
                // Make sure to release all marshalled values so far (this shouldn't ever throw)
                for (int j = 0; j < i; j++)
                {
                    WindowsRuntimeUnknownMarshaller.Free(items[j]);
                }

                throw;
            }

            return (uint)itemCount;
        }
    }
}

/// <summary>
/// Extensions for the <see cref="IListAdapter{T}"/> type for reference types.
/// </summary>
[WindowsRuntimeImplementationOnlyMember]
public static class IListAdapterReferenceTypeExtensions
{
    extension<T>(IListAdapter<T>)
        where T : class
    {
        /// <inheritdoc cref="IListAdapterExtensions.GetMany(IList{string}, uint, uint, void**)"/>
        public static unsafe uint GetMany<TElementMarshaller>(IList<T> list, uint startIndex, uint itemsSize, void** items)
            where TElementMarshaller : IWindowsRuntimeReferenceTypeElementMarshaller<T>
        {
            int count = list.Count;

            if (startIndex == count)
            {
                return 0;
            }

            ArgumentOutOfRangeException.ThrowIfIndexLargerThanMaxValue(startIndex, count);

            if (itemsSize == 0)
            {
                return 0;
            }

            ArgumentNullException.ThrowIfNull(items);

            int itemCount = int.Min((int)itemsSize, count - (int)startIndex);
            int i = 0;

            try
            {
                for (; i < itemCount; i++)
                {
                    items[i] = TElementMarshaller.ConvertToUnmanaged(list[i + (int)startIndex]).DetachThisPtrUnsafe();
                }
            }
            catch
            {
                for (int j = 0; j < i; j++)
                {
                    WindowsRuntimeUnknownMarshaller.Free(items[j]);
                }

                throw;
            }

            return (uint)itemCount;
        }
    }
}
