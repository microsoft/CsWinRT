// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System;

namespace WindowsRuntime.InteropGenerator.Models;

/// <summary>The vtable implementation selected for <c>IVector&lt;string&gt;</c> or <c>IVectorView&lt;string&gt;</c> based on the concrete receiver's <c>IndexOf</c> requirements.</summary>
internal enum StringListSearchKind
{
    /// <summary>Uses the collection's <c>IList&lt;string&gt;.IndexOf</c> implementation for vectors, or interface count and indexing for vector views.</summary>
    General,

    /// <summary>Searches a string array's element span.</summary>
    OptimizedArray,

    /// <summary>Searches a list's element span after verifying the relevant interface mappings.</summary>
    OptimizedList
}

/// <summary>Names the shared types that provide string collection vtables.</summary>
internal static class StringListSearchKindExtensions
{
    /// <summary>Gets the metadata name suffix and emission lookup key for a search implementation.</summary>
    /// <param name="kind">The selected vtable implementation.</param>
    /// <returns>The shared implementation name.</returns>
    public static string GetImplementationName(this StringListSearchKind kind)
    {
        return kind switch
        {
            StringListSearchKind.General => "Impl",
            StringListSearchKind.OptimizedArray => "OptimizedArraySearchImpl",
            StringListSearchKind.OptimizedList => "OptimizedListSearchImpl",
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };
    }
}
