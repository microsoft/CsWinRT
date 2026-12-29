using WindowsRuntime.InteropServices;

// Unknown keys, including null-valued entries, must not enable IDIC or reach the forwarder.
#pragma warning disable CSWINRT3004 // This fixture deliberately supplies projection metadata
[assembly: WindowsRuntimeReferenceAssemblyMetadata("CsWinRT.SmokeTests.FutureMetadata", null)]
#pragma warning restore CSWINRT3004
