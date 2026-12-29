[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)] [string] $LayoutDir,
    [Parameter(Mandatory = $true)] [string] $OutputDir
)

$ErrorActionPreference = 'Stop'

$executable = Join-Path (Resolve-Path -LiteralPath $LayoutDir).Path 'ObjectLifetimeTests.Lifted.exe'
if (-not (Test-Path -LiteralPath $executable)) {
    throw "Object Lifetime test executable not found at $executable"
}

$OutputDir = [System.IO.Path]::GetFullPath($OutputDir)
New-Item -ItemType Directory -Force $OutputDir | Out-Null
$stdout = Join-Path $OutputDir 'stdout.log'
$stderr = Join-Path $OutputDir 'stderr.log'

# Launch the apphost, not dotnet, so unpackaged WinUI initializes from the test layout
$process = Start-Process -FilePath $executable -WorkingDirectory $LayoutDir `
    -ArgumentList "--report-trx --results-directory `"$OutputDir`" --output Detailed" `
    -RedirectStandardOutput $stdout -RedirectStandardError $stderr -Wait -PassThru

Get-Content -LiteralPath $stdout, $stderr | ForEach-Object { Write-Host $_ }
if ($process.ExitCode -ne 0) {
    exit $process.ExitCode
}
if (-not (Get-ChildItem -LiteralPath $OutputDir -Filter '*.trx')) {
    throw "Object Lifetime tests did not produce a TRX report in $OutputDir"
}
