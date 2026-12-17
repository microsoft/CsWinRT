// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Reflection;
using Windows.Foundation;
using WindowsRuntime.InteropServices;

[assembly: global::System.Runtime.Versioning.SupportedOSPlatform("Windows")]

namespace ABI.Test
{
    public static unsafe class ManagedExports
    {
        private static readonly IActivationFactory Factory = new ActivationFactory();

        static ManagedExports()
        {
            // Either fixture can be the first assembly activated by the native host
            if (Assembly.GetEntryAssembly() is null)
            {
                Assembly.SetEntryAssembly(typeof(ManagedExports).Assembly);
            }
        }

        public static void* GetActivationFactory(ReadOnlySpan<char> classId)
        {
            if (!classId.SequenceEqual("TestHost.ProbeByHost"))
            {
                return null;
            }

            Guid iid = typeof(IActivationFactory).GUID;
            return WindowsRuntimeMarshal.ConvertToUnmanaged(Factory, in iid);
        }

        private static void Main() { }
    }

    file sealed class ActivationFactory : IActivationFactory
    {
        public object ActivateInstance() => new global::TestHost.ProbeByHost();
    }
}

namespace TestHost
{
    public sealed class ProbeByHost : IStringable
    {
        [UnconditionalSuppressMessage("SingleFile", "IL3000", Justification = "The host test deploys this fixture as a loose assembly.")]
        public override string ToString() => Path.GetFileName(typeof(ProbeByHost).Assembly.Location);
    }
}
