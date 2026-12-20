# Run only a separate /DSmokeTest build. No Start menu shortcuts or uninstall registration.
[CmdletBinding()]
param([string]$Compiler)
$ErrorActionPreference = 'Stop'
$output = & (Join-Path $PSScriptRoot 'Build.ps1') -Compiler $Compiler -SmokeTest -Portable
$setup = $output | Where-Object { $_ -is [IO.FileInfo] } | Select-Object -Last 1
if (-not $setup -or $setup.Directory.Name -notmatch '^setup-[0-9a-f]{32}$') { throw 'Missing test build' }
$portable = Get-Item -LiteralPath ($setup.FullName -replace '-Setup\.exe$', '-Portable.zip')
foreach ($algorithm in 'SHA256','MD5') {
    $expectedLines = foreach ($file in $setup,$portable) {
        (Get-FileHash -LiteralPath $file.FullName -Algorithm $algorithm).Hash.ToLowerInvariant() + '  ' + $file.Name
    }
    $manifest = Join-Path $setup.Directory.FullName ($algorithm + 'SUMS.txt')
    if ([IO.File]::ReadAllText($manifest) -cne (($expectedLines -join "`n") + "`n")) { throw "Invalid $algorithm manifest" }
    Write-Output "OK $algorithm installer and ZIP"
}
$install = Join-Path $setup.Directory.FullName 'Install test'
if (Test-Path -LiteralPath $install) { throw 'Test directory already in use' }
function Invoke-SetupCheck([string]$Path, [string[]]$Options) {
    $job = Start-Process -FilePath $Path -ArgumentList $Options -WindowStyle Hidden -Wait -PassThru
    if ($job.ExitCode -ne 0) { throw "Setup exit code $($job.ExitCode). See test log." }
}
$windows = (Get-UICulture).TwoLetterISOLanguageName
$auto = if ($windows -in 'pl','es','de','zh') { $windows } else { 'en' }
$base = @('/VERYSILENT','/NORESTART','/SUPPRESSMSGBOXES','/SP-')
$config = Join-Path $install 'VolcaDesk.config.json'
$fixture = Join-Path $install 'User file.txt'
$language = Join-Path $install 'VolcaDesk.install.ini'
foreach ($code in 'auto','en','pl','de','es','zh') {
    $expected = if ($code -eq 'auto') { $auto } else { $code }
    $options = $base + @('/NOICONS',('/DIR="' + $install + '"'),('/LOG="' + $setup.Directory.FullName + '\test-' + $code + '.log"'))
    if ($code -ne 'auto') { $options += "/LANG=$code" }
    Invoke-SetupCheck $setup.FullName $options
    if ((Get-Content -LiteralPath $language) -notcontains "Language=$expected") { throw "Language $code expected $expected" }
    foreach ($file in 'VolcaDesk.exe','VolcaPort.exe','coreclr.dll','VDESK-Beat.mid','VolcaDesk-LICENSE.txt','NAudio-LICENSE.txt','unins000.exe') {
        if (-not (Test-Path -LiteralPath (Join-Path $install $file))) { throw "Missing $file" }
    }
    if ($code -eq 'auto') {
        Set-Content -LiteralPath $config -Encoding ascii -Value '{"debug":{"verifySampleReads":true}}'
        Set-Content -LiteralPath $fixture -Encoding ascii -Value 'test'
    }
    if ((Get-Content -LiteralPath $config -Raw) -notmatch 'true') { throw 'Reinstallation overwrote custom settings' }
    Write-Output "OK installer $code -> $expected"
}
Invoke-SetupCheck (Join-Path $install 'unins000.exe') $base
if ((Test-Path -LiteralPath $language) -or (Test-Path -LiteralPath (Join-Path $install 'VolcaDesk.exe')) -or
    -not (Test-Path -LiteralPath $fixture) -or -not (Test-Path -LiteralPath $config)) { throw 'Unexpected uninstall result' }
Write-Output 'OK uninstall preserved user files and settings'
