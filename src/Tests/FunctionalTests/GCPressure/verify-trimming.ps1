#Requires -Version 7.2
[CmdletBinding()]
param (
    [Parameter(Mandatory = $true)] [string] $DgmlPath,
    [switch] $ExpectMemoryPressure
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

# The runtime also uses the memory pressure methods to support XAML reference tracking ('IReferenceTrackerHost'), so they are
# always in the binary. We need the dependency graph from the compiler to verify that 'WinRT.Runtime' doesn't call them.
$targets = @{}
$links = [Collections.Generic.List[object]]::new()
$labels = @{}
$settings = [Xml.XmlReaderSettings]::new()
$settings.DtdProcessing = [Xml.DtdProcessing]::Prohibit
$settings.XmlResolver = $null

# The nodes and links are not guaranteed to be in any specific order, so the callers are resolved with a second pass
foreach ($pass in 1, 2) {
    $reader = [Xml.XmlReader]::Create((Get-Item -LiteralPath $DgmlPath).FullName, $settings)
    try {
        while ($reader.Read()) {
            if ($reader.NodeType -ne [Xml.XmlNodeType]::Element) {
                continue
            }

            if ($reader.LocalName -ceq 'Node') {
                $label = $reader.GetAttribute('Label')
                if ($pass -eq 1 -and $label -cmatch 'System_GC__(?:Add|Remove)MemoryPressure$') {
                    $targets[$reader.GetAttribute('Id')] = $label
                }
                elseif ($pass -eq 2) {
                    $labels[$reader.GetAttribute('Id')] = $label
                }
            }
            elseif ($pass -eq 2 -and $reader.LocalName -ceq 'Link' -and $targets.ContainsKey($reader.GetAttribute('Target'))) {
                $links.Add([pscustomobject]@{ Source = $reader.GetAttribute('Source'); Target = $reader.GetAttribute('Target') })
            }
        }
    }
    finally {
        $reader.Dispose()
    }
}

$callers = @($links | ForEach-Object { "$($labels[$_.Source]) -> $($targets[$_.Target])" } | Sort-Object -Unique)
$runtimeCallers = @($callers | Where-Object { $_ -cmatch '^WinRT_Runtime_' })

# The callers from the runtime are always expected, so they can be used to validate that the graph is being read correctly
if (@($callers | Where-Object { $_ -cmatch 'ReferenceTrackerHost' }).Count -eq 0) {
    throw "The known callers of the memory pressure methods were not found.`n$($callers -join "`n")"
}

foreach ($name in 'AddMemoryPressure', 'RemoveMemoryPressure') {
    $count = @($runtimeCallers | Where-Object { $_ -cmatch "$name$" }).Count

    if ($ExpectMemoryPressure -and $count -eq 0) {
        throw "'WinRT.Runtime' is not calling 'GC.$name', but it should do so by default.`n$($callers -join "`n")"
    }

    if (-not $ExpectMemoryPressure -and $count -ne 0) {
        throw "'WinRT.Runtime' is calling 'GC.$name', but that should be trimmed when the feature switch is disabled.`n$($callers -join "`n")"
    }
}

Write-Host "Verified memory pressure trimming (expected=$ExpectMemoryPressure): $($runtimeCallers.Count) of $($callers.Count) calls are from 'WinRT.Runtime'."
