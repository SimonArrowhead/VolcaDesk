# Only hash the explicitly requested release artifacts, never the entire build directory.
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Directory,
    [Parameter(Mandatory)][ValidatePattern('^\d+\.\d+\.\d+$')][string]$Version,
    [switch]$Portable
)
$ErrorActionPreference = 'Stop'
$directoryPath = (Get-Item -LiteralPath $Directory).FullName
$prefix = "VolcaDesk-$Version-beta-win-x64"
$names = @("$prefix-Setup.exe")
if ($Portable) { $names += "$prefix-Portable.zip" }

foreach ($algorithm in 'SHA256','MD5') {
    $lines = foreach ($name in $names) {
        $file = Get-Item -LiteralPath (Join-Path $directoryPath $name)
        if ($file.Length -le 0) { throw "Empty package: $name" }
        $hash = (Get-FileHash -LiteralPath $file.FullName -Algorithm $algorithm).Hash
        $hash.ToLowerInvariant() + '  ' + $name
    }
    # GNU *sum --check format, ASCII with LF, no BOM or local paths.
    $path = Join-Path $directoryPath ($algorithm + 'SUMS.txt')
    [IO.File]::WriteAllText($path, ($lines -join "`n") + "`n", [Text.Encoding]::ASCII)
}
