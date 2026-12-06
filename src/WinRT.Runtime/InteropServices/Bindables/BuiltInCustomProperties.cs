// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System;
using System.Collections;
using System.Collections.Specialized;
using System.ComponentModel;

namespace WindowsRuntime.InteropServices;

/// <summary>
/// Caches read-only descriptors for the public instance properties of <see cref="Uri"/> used by XAML binding.
/// </summary>
internal static unsafe class UriCustomProperties
{
    /// <summary>The <see cref="Uri.AbsolutePath"/> descriptor.</summary>
    private static readonly WindowsRuntimeCustomProperty AbsolutePath = WindowsRuntimeCustomProperty.Create(nameof(Uri.AbsolutePath), typeof(string), &GetAbsolutePath);
    /// <summary>The <see cref="Uri.AbsoluteUri"/> descriptor.</summary>
    private static readonly WindowsRuntimeCustomProperty AbsoluteUri = WindowsRuntimeCustomProperty.Create(nameof(Uri.AbsoluteUri), typeof(string), &GetAbsoluteUri);
    /// <summary>The <see cref="Uri.LocalPath"/> descriptor.</summary>
    private static readonly WindowsRuntimeCustomProperty LocalPath = WindowsRuntimeCustomProperty.Create(nameof(Uri.LocalPath), typeof(string), &GetLocalPath);
    /// <summary>The <see cref="Uri.Authority"/> descriptor.</summary>
    private static readonly WindowsRuntimeCustomProperty Authority = WindowsRuntimeCustomProperty.Create(nameof(Uri.Authority), typeof(string), &GetAuthority);
    /// <summary>The <see cref="Uri.HostNameType"/> descriptor.</summary>
    private static readonly WindowsRuntimeCustomProperty HostNameType = WindowsRuntimeCustomProperty.Create(nameof(Uri.HostNameType), typeof(UriHostNameType), &GetHostNameType);
    /// <summary>The <see cref="Uri.IsDefaultPort"/> descriptor.</summary>
    private static readonly WindowsRuntimeCustomProperty IsDefaultPort = WindowsRuntimeCustomProperty.Create(nameof(Uri.IsDefaultPort), typeof(bool), &GetIsDefaultPort);
    /// <summary>The <see cref="Uri.IsFile"/> descriptor.</summary>
    private static readonly WindowsRuntimeCustomProperty IsFile = WindowsRuntimeCustomProperty.Create(nameof(Uri.IsFile), typeof(bool), &GetIsFile);
    /// <summary>The <see cref="Uri.IsLoopback"/> descriptor.</summary>
    private static readonly WindowsRuntimeCustomProperty IsLoopback = WindowsRuntimeCustomProperty.Create(nameof(Uri.IsLoopback), typeof(bool), &GetIsLoopback);
    /// <summary>The <see cref="Uri.PathAndQuery"/> descriptor.</summary>
    private static readonly WindowsRuntimeCustomProperty PathAndQuery = WindowsRuntimeCustomProperty.Create(nameof(Uri.PathAndQuery), typeof(string), &GetPathAndQuery);
    /// <summary>The <see cref="Uri.Segments"/> descriptor.</summary>
    private static readonly WindowsRuntimeCustomProperty Segments = WindowsRuntimeCustomProperty.Create(nameof(Uri.Segments), typeof(string[]), &GetSegments);
    /// <summary>The <see cref="Uri.IsUnc"/> descriptor.</summary>
    private static readonly WindowsRuntimeCustomProperty IsUnc = WindowsRuntimeCustomProperty.Create(nameof(Uri.IsUnc), typeof(bool), &GetIsUnc);
    /// <summary>The <see cref="Uri.Host"/> descriptor.</summary>
    private static readonly WindowsRuntimeCustomProperty Host = WindowsRuntimeCustomProperty.Create(nameof(Uri.Host), typeof(string), &GetHost);
    /// <summary>The <see cref="Uri.Port"/> descriptor.</summary>
    private static readonly WindowsRuntimeCustomProperty Port = WindowsRuntimeCustomProperty.Create(nameof(Uri.Port), typeof(int), &GetPort);
    /// <summary>The <see cref="Uri.Query"/> descriptor.</summary>
    private static readonly WindowsRuntimeCustomProperty Query = WindowsRuntimeCustomProperty.Create(nameof(Uri.Query), typeof(string), &GetQuery);
    /// <summary>The <see cref="Uri.Fragment"/> descriptor.</summary>
    private static readonly WindowsRuntimeCustomProperty Fragment = WindowsRuntimeCustomProperty.Create(nameof(Uri.Fragment), typeof(string), &GetFragment);
    /// <summary>The <see cref="Uri.Scheme"/> descriptor.</summary>
    private static readonly WindowsRuntimeCustomProperty Scheme = WindowsRuntimeCustomProperty.Create(nameof(Uri.Scheme), typeof(string), &GetScheme);
    /// <summary>The <see cref="Uri.OriginalString"/> descriptor.</summary>
    private static readonly WindowsRuntimeCustomProperty OriginalString = WindowsRuntimeCustomProperty.Create(nameof(Uri.OriginalString), typeof(string), &GetOriginalString);
    /// <summary>The <see cref="Uri.DnsSafeHost"/> descriptor.</summary>
    private static readonly WindowsRuntimeCustomProperty DnsSafeHost = WindowsRuntimeCustomProperty.Create(nameof(Uri.DnsSafeHost), typeof(string), &GetDnsSafeHost);
    /// <summary>The <see cref="Uri.IdnHost"/> descriptor.</summary>
    private static readonly WindowsRuntimeCustomProperty IdnHost = WindowsRuntimeCustomProperty.Create(nameof(Uri.IdnHost), typeof(string), &GetIdnHost);
    /// <summary>The <see cref="Uri.IsAbsoluteUri"/> descriptor.</summary>
    private static readonly WindowsRuntimeCustomProperty IsAbsoluteUri = WindowsRuntimeCustomProperty.Create(nameof(Uri.IsAbsoluteUri), typeof(bool), &GetIsAbsoluteUri);
    /// <summary>The <see cref="Uri.UserEscaped"/> descriptor.</summary>
    private static readonly WindowsRuntimeCustomProperty UserEscaped = WindowsRuntimeCustomProperty.Create(nameof(Uri.UserEscaped), typeof(bool), &GetUserEscaped);
    /// <summary>The <see cref="Uri.UserInfo"/> descriptor.</summary>
    private static readonly WindowsRuntimeCustomProperty UserInfo = WindowsRuntimeCustomProperty.Create(nameof(Uri.UserInfo), typeof(string), &GetUserInfo);

    /// <summary>Looks up a CLR property without reflection or allocating a property name.</summary>
    /// <param name="name">The property name.</param>
    /// <returns>The cached descriptor, or <see langword="null"/> if no CLR property name matches.</returns>
    public static WindowsRuntimeCustomProperty? Get(ReadOnlySpan<char> name)
    {
        return name switch
        {
            nameof(Uri.AbsolutePath) => AbsolutePath,
            nameof(Uri.AbsoluteUri) => AbsoluteUri,
            nameof(Uri.LocalPath) => LocalPath,
            nameof(Uri.Authority) => Authority,
            nameof(Uri.HostNameType) => HostNameType,
            nameof(Uri.IsDefaultPort) => IsDefaultPort,
            nameof(Uri.IsFile) => IsFile,
            nameof(Uri.IsLoopback) => IsLoopback,
            nameof(Uri.PathAndQuery) => PathAndQuery,
            nameof(Uri.Segments) => Segments,
            nameof(Uri.IsUnc) => IsUnc,
            nameof(Uri.Host) => Host,
            nameof(Uri.Port) => Port,
            nameof(Uri.Query) => Query,
            nameof(Uri.Fragment) => Fragment,
            nameof(Uri.Scheme) => Scheme,
            nameof(Uri.OriginalString) => OriginalString,
            nameof(Uri.DnsSafeHost) => DnsSafeHost,
            nameof(Uri.IdnHost) => IdnHost,
            nameof(Uri.IsAbsoluteUri) => IsAbsoluteUri,
            nameof(Uri.UserEscaped) => UserEscaped,
            nameof(Uri.UserInfo) => UserInfo,
            _ => null
        };
    }

    /// <summary>Reads <see cref="Uri.AbsolutePath"/> from its owner.</summary>
    /// <param name="target">The property owner.</param>
    /// <returns>The CLR property value.</returns>
    private static object? GetAbsolutePath(object target)
    {
        return ((Uri)target).AbsolutePath;
    }

    /// <summary>Reads <see cref="Uri.AbsoluteUri"/> from its owner.</summary>
    /// <param name="target">The property owner.</param>
    /// <returns>The CLR property value.</returns>
    private static object? GetAbsoluteUri(object target)
    {
        return ((Uri)target).AbsoluteUri;
    }

    /// <summary>Reads <see cref="Uri.LocalPath"/> from its owner.</summary>
    /// <param name="target">The property owner.</param>
    /// <returns>The CLR property value.</returns>
    private static object? GetLocalPath(object target)
    {
        return ((Uri)target).LocalPath;
    }

    /// <summary>Reads <see cref="Uri.Authority"/> from its owner.</summary>
    /// <param name="target">The property owner.</param>
    /// <returns>The CLR property value.</returns>
    private static object? GetAuthority(object target)
    {
        return ((Uri)target).Authority;
    }

    /// <summary>Reads <see cref="Uri.HostNameType"/> from its owner.</summary>
    /// <param name="target">The property owner.</param>
    /// <returns>The CLR property value.</returns>
    private static object? GetHostNameType(object target)
    {
        return ((Uri)target).HostNameType;
    }

    /// <summary>Reads <see cref="Uri.IsDefaultPort"/> from its owner.</summary>
    /// <param name="target">The property owner.</param>
    /// <returns>The CLR property value.</returns>
    private static object? GetIsDefaultPort(object target)
    {
        return ((Uri)target).IsDefaultPort;
    }

    /// <summary>Reads <see cref="Uri.IsFile"/> from its owner.</summary>
    /// <param name="target">The property owner.</param>
    /// <returns>The CLR property value.</returns>
    private static object? GetIsFile(object target)
    {
        return ((Uri)target).IsFile;
    }

    /// <summary>Reads <see cref="Uri.IsLoopback"/> from its owner.</summary>
    /// <param name="target">The property owner.</param>
    /// <returns>The CLR property value.</returns>
    private static object? GetIsLoopback(object target)
    {
        return ((Uri)target).IsLoopback;
    }

    /// <summary>Reads <see cref="Uri.PathAndQuery"/> from its owner.</summary>
    /// <param name="target">The property owner.</param>
    /// <returns>The CLR property value.</returns>
    private static object? GetPathAndQuery(object target)
    {
        return ((Uri)target).PathAndQuery;
    }

    /// <summary>Reads <see cref="Uri.Segments"/> from its owner.</summary>
    /// <param name="target">The property owner.</param>
    /// <returns>The CLR property value.</returns>
    private static object? GetSegments(object target)
    {
        return ((Uri)target).Segments;
    }

    /// <summary>Reads <see cref="Uri.IsUnc"/> from its owner.</summary>
    /// <param name="target">The property owner.</param>
    /// <returns>The CLR property value.</returns>
    private static object? GetIsUnc(object target)
    {
        return ((Uri)target).IsUnc;
    }

    /// <summary>Reads <see cref="Uri.Host"/> from its owner.</summary>
    /// <param name="target">The property owner.</param>
    /// <returns>The CLR property value.</returns>
    private static object? GetHost(object target)
    {
        return ((Uri)target).Host;
    }

    /// <summary>Reads <see cref="Uri.Port"/> from its owner.</summary>
    /// <param name="target">The property owner.</param>
    /// <returns>The CLR property value.</returns>
    private static object? GetPort(object target)
    {
        return ((Uri)target).Port;
    }

    /// <summary>Reads <see cref="Uri.Query"/> from its owner.</summary>
    /// <param name="target">The property owner.</param>
    /// <returns>The CLR property value.</returns>
    private static object? GetQuery(object target)
    {
        return ((Uri)target).Query;
    }

    /// <summary>Reads <see cref="Uri.Fragment"/> from its owner.</summary>
    /// <param name="target">The property owner.</param>
    /// <returns>The CLR property value.</returns>
    private static object? GetFragment(object target)
    {
        return ((Uri)target).Fragment;
    }

    /// <summary>Reads <see cref="Uri.Scheme"/> from its owner.</summary>
    /// <param name="target">The property owner.</param>
    /// <returns>The CLR property value.</returns>
    private static object? GetScheme(object target)
    {
        return ((Uri)target).Scheme;
    }

    /// <summary>Reads <see cref="Uri.OriginalString"/> from its owner.</summary>
    /// <param name="target">The property owner.</param>
    /// <returns>The CLR property value.</returns>
    private static object? GetOriginalString(object target)
    {
        return ((Uri)target).OriginalString;
    }

    /// <summary>Reads <see cref="Uri.DnsSafeHost"/> from its owner.</summary>
    /// <param name="target">The property owner.</param>
    /// <returns>The CLR property value.</returns>
    private static object? GetDnsSafeHost(object target)
    {
        return ((Uri)target).DnsSafeHost;
    }

    /// <summary>Reads <see cref="Uri.IdnHost"/> from its owner.</summary>
    /// <param name="target">The property owner.</param>
    /// <returns>The CLR property value.</returns>
    private static object? GetIdnHost(object target)
    {
        return ((Uri)target).IdnHost;
    }

    /// <summary>Reads <see cref="Uri.IsAbsoluteUri"/> from its owner.</summary>
    /// <param name="target">The property owner.</param>
    /// <returns>The CLR property value.</returns>
    private static object? GetIsAbsoluteUri(object target)
    {
        return ((Uri)target).IsAbsoluteUri;
    }

    /// <summary>Reads <see cref="Uri.UserEscaped"/> from its owner.</summary>
    /// <param name="target">The property owner.</param>
    /// <returns>The CLR property value.</returns>
    private static object? GetUserEscaped(object target)
    {
        return ((Uri)target).UserEscaped;
    }

    /// <summary>Reads <see cref="Uri.UserInfo"/> from its owner.</summary>
    /// <param name="target">The property owner.</param>
    /// <returns>The CLR property value.</returns>
    private static object? GetUserInfo(object target)
    {
        return ((Uri)target).UserInfo;
    }
}

/// <summary>
/// Caches a read-only descriptor for <see cref="PropertyChangedEventArgs.PropertyName"/> used by XAML binding.
/// </summary>
internal static unsafe class PropertyChangedEventArgsCustomProperties
{
    /// <summary>The <see cref="PropertyChangedEventArgs.PropertyName"/> descriptor.</summary>
    private static readonly WindowsRuntimeCustomProperty PropertyName = WindowsRuntimeCustomProperty.Create(
        nameof(PropertyChangedEventArgs.PropertyName), typeof(string), &GetPropertyName);

    /// <summary>Looks up a CLR property.</summary>
    /// <param name="name">The property name.</param>
    /// <returns>The cached descriptor, or <see langword="null"/> if no CLR property name matches.</returns>
    public static WindowsRuntimeCustomProperty? Get(ReadOnlySpan<char> name)
    {
        return name switch
        {
            nameof(PropertyChangedEventArgs.PropertyName) => PropertyName,
            _ => null
        };
    }

    /// <summary>Reads <see cref="PropertyChangedEventArgs.PropertyName"/> from its owner.</summary>
    /// <param name="target">The property owner.</param>
    /// <returns>The CLR property value.</returns>
    private static object? GetPropertyName(object target)
    {
        return ((PropertyChangedEventArgs)target).PropertyName;
    }
}

/// <summary>
/// Caches a read-only descriptor for <see cref="DataErrorsChangedEventArgs.PropertyName"/> used by XAML binding.
/// </summary>
internal static unsafe class DataErrorsChangedEventArgsCustomProperties
{
    /// <summary>The <see cref="DataErrorsChangedEventArgs.PropertyName"/> descriptor.</summary>
    private static readonly WindowsRuntimeCustomProperty PropertyName = WindowsRuntimeCustomProperty.Create(
        nameof(DataErrorsChangedEventArgs.PropertyName), typeof(string), &GetPropertyName);

    /// <summary>Looks up a CLR property.</summary>
    /// <param name="name">The property name.</param>
    /// <returns>The cached descriptor, or <see langword="null"/> if no CLR property name matches.</returns>
    public static WindowsRuntimeCustomProperty? Get(ReadOnlySpan<char> name)
    {
        return name switch
        {
            nameof(DataErrorsChangedEventArgs.PropertyName) => PropertyName,
            _ => null
        };
    }

    /// <summary>Reads <see cref="DataErrorsChangedEventArgs.PropertyName"/> from its owner.</summary>
    /// <param name="target">The property owner.</param>
    /// <returns>The CLR property value.</returns>
    private static object? GetPropertyName(object target)
    {
        return ((DataErrorsChangedEventArgs)target).PropertyName;
    }
}

/// <summary>
/// Caches read-only descriptors for the public instance properties of <see cref="NotifyCollectionChangedEventArgs"/> used by XAML binding.
/// </summary>
internal static unsafe class NotifyCollectionChangedEventArgsCustomProperties
{
    /// <summary>The <see cref="NotifyCollectionChangedEventArgs.Action"/> descriptor.</summary>
    private static readonly WindowsRuntimeCustomProperty Action = WindowsRuntimeCustomProperty.Create(nameof(NotifyCollectionChangedEventArgs.Action), typeof(NotifyCollectionChangedAction), &GetAction);
    /// <summary>The <see cref="NotifyCollectionChangedEventArgs.NewItems"/> descriptor.</summary>
    private static readonly WindowsRuntimeCustomProperty NewItems = WindowsRuntimeCustomProperty.Create(nameof(NotifyCollectionChangedEventArgs.NewItems), typeof(IList), &GetNewItems);
    /// <summary>The <see cref="NotifyCollectionChangedEventArgs.OldItems"/> descriptor.</summary>
    private static readonly WindowsRuntimeCustomProperty OldItems = WindowsRuntimeCustomProperty.Create(nameof(NotifyCollectionChangedEventArgs.OldItems), typeof(IList), &GetOldItems);
    /// <summary>The <see cref="NotifyCollectionChangedEventArgs.NewStartingIndex"/> descriptor.</summary>
    private static readonly WindowsRuntimeCustomProperty NewStartingIndex = WindowsRuntimeCustomProperty.Create(nameof(NotifyCollectionChangedEventArgs.NewStartingIndex), typeof(int), &GetNewStartingIndex);
    /// <summary>The <see cref="NotifyCollectionChangedEventArgs.OldStartingIndex"/> descriptor.</summary>
    private static readonly WindowsRuntimeCustomProperty OldStartingIndex = WindowsRuntimeCustomProperty.Create(nameof(NotifyCollectionChangedEventArgs.OldStartingIndex), typeof(int), &GetOldStartingIndex);

    /// <summary>Looks up a CLR property.</summary>
    /// <param name="name">The property name.</param>
    /// <returns>The cached descriptor, or <see langword="null"/> if no CLR property name matches.</returns>
    public static WindowsRuntimeCustomProperty? Get(ReadOnlySpan<char> name)
    {
        return name switch
        {
            nameof(NotifyCollectionChangedEventArgs.Action) => Action,
            nameof(NotifyCollectionChangedEventArgs.NewItems) => NewItems,
            nameof(NotifyCollectionChangedEventArgs.OldItems) => OldItems,
            nameof(NotifyCollectionChangedEventArgs.NewStartingIndex) => NewStartingIndex,
            nameof(NotifyCollectionChangedEventArgs.OldStartingIndex) => OldStartingIndex,
            _ => null
        };
    }

    /// <summary>Reads <see cref="NotifyCollectionChangedEventArgs.Action"/> from its owner.</summary>
    /// <param name="target">The property owner.</param>
    /// <returns>The CLR property value.</returns>
    private static object? GetAction(object target)
    {
        return ((NotifyCollectionChangedEventArgs)target).Action;
    }

    /// <summary>Reads <see cref="NotifyCollectionChangedEventArgs.NewItems"/> from its owner.</summary>
    /// <param name="target">The property owner.</param>
    /// <returns>The CLR property value.</returns>
    private static object? GetNewItems(object target)
    {
        return ((NotifyCollectionChangedEventArgs)target).NewItems;
    }

    /// <summary>Reads <see cref="NotifyCollectionChangedEventArgs.OldItems"/> from its owner.</summary>
    /// <param name="target">The property owner.</param>
    /// <returns>The CLR property value.</returns>
    private static object? GetOldItems(object target)
    {
        return ((NotifyCollectionChangedEventArgs)target).OldItems;
    }

    /// <summary>Reads <see cref="NotifyCollectionChangedEventArgs.NewStartingIndex"/> from its owner.</summary>
    /// <param name="target">The property owner.</param>
    /// <returns>The CLR property value.</returns>
    private static object? GetNewStartingIndex(object target)
    {
        return ((NotifyCollectionChangedEventArgs)target).NewStartingIndex;
    }

    /// <summary>Reads <see cref="NotifyCollectionChangedEventArgs.OldStartingIndex"/> from its owner.</summary>
    /// <param name="target">The property owner.</param>
    /// <returns>The CLR property value.</returns>
    private static object? GetOldStartingIndex(object target)
    {
        return ((NotifyCollectionChangedEventArgs)target).OldStartingIndex;
    }
}
