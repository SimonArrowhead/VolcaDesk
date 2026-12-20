# Run only a separate /DSmokeTest build. No Start menu shortcuts or uninstall registration.
[CmdletBinding()]
param([string]$Compiler)
$ErrorActionPreference = 'Stop'
# The isolated build deliberately omits [Run]. Check the real finish page separately.
$finish = @(Get-Content -LiteralPath (Join-Path $PSScriptRoot 'VolcaDesk.iss') -Encoding UTF8 |
    Where-Object { $_ -match '^Filename:.*Flags:.*\bpostinstall\b' })
if ($finish.Count -ne 2 -or $finish -match '\bunchecked\b' -or $finish -notmatch '\bskipifsilent\b' -or
    $finish[0] -notlike '*{app}\VolcaDesk.exe*' -or -not $finish[1].Contains('ms-settings:defaultapps?registeredAppUser=VolcaDesk')) {
    throw 'Expected two checked actions on the interactive finish page only'
}
Write-Output 'OK finish page defaults and silent mode'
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
$testRoot = 'Software\VolcaDesk-' + $setup.Directory.Name
$keys = "HKCU:\$testRoot"
if (Test-Path -LiteralPath $keys) { throw 'Test registration already exists' }
foreach ($code in 'auto','en','pl','de','es','zh') {
    $expected = if ($code -eq 'auto') { $auto } else { $code }
    # Test the scanner with isolated device and software records, never real driver keys.
    $device = "$keys\Fixture\USB\Demo"
    $class = "$keys\Fixture\Class\Driver"
    $tools = "$keys\Fixture\Apps\Demo"
    foreach ($key in $device,$class,$tools) { New-Item -Path $key -Force | Out-Null }
    $legacy = $code -in 'en','de','zh'
    $hasTools = $code -in 'pl','es','zh'
    Set-ItemProperty -LiteralPath $device -Name Service -Value $(if ($legacy) { 'KORGUMDS' } else { 'USBMidi2' })
    Set-ItemProperty -LiteralPath $device -Name Driver -Value 'Driver'
    Set-ItemProperty -LiteralPath $class -Name DriverVersion -Value $(if ($legacy) { '1.15.63.1' } else { '10.0.26100.10068' })
    Set-ItemProperty -LiteralPath $tools -Name DisplayName -Value $(if ($hasTools) { 'KORG USB-MIDI Driver Tools for Windows' } else { 'KORG volca sample Librarian' })
    Set-ItemProperty -LiteralPath $tools -Name DisplayVersion -Value '1.15.6301'
    $options = $base + @('/NOICONS',('/DIR="' + $install + '"'),('/LOG="' + $setup.Directory.FullName + '\test-' + $code + '.log"'))
    if ($code -ne 'auto') { $options += "/LANG=$code" }
    Invoke-SetupCheck $setup.FullName $options
    $driver = if ($legacy) { 'KORG USB-MIDI 1.15.63.1' } elseif ($hasTools) { 'KORG USB-MIDI Tools 1.15.6301' } else { '' }
    $log = Join-Path $setup.Directory.FullName "test-$code.log"
    if (-not (Select-String -LiteralPath $log -SimpleMatch "VolcaDesk MIDI fixture [$driver]" -Quiet)) { throw "Invalid MIDI check $code" }
    Write-Output "OK MIDI detection $code [$driver]"
    $command = (Get-Item -LiteralPath "$keys\Classes\VolcaDesk.Library\shell\open\command").GetValue('')
    $progids = (Get-Item -LiteralPath "$keys\Classes\.vlcspllib\OpenWithProgids").GetValueNames()
    $caps = (Get-Item -LiteralPath "$keys\RegisteredApplications").GetValue('VolcaDesk')
    $handler = (Get-Item -LiteralPath "HKCU:\$caps\FileAssociations").GetValue('.vlcspllib')
    if ($command -ne ('"' + $install + '\VolcaDesk.exe" "%1"') -or $progids -notcontains 'VolcaDesk.Library' -or
        $caps -ne "$testRoot\VolcaDesk\Capabilities" -or $handler -ne 'VolcaDesk.Library' -or
        $null -ne (Get-Item -LiteralPath "$keys\Classes\.vlcspllib").GetValue('')) { throw 'Invalid library registration' }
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
if (Test-Path -LiteralPath $keys) { throw 'Test file registration survived uninstall' }
if ((Test-Path -LiteralPath $language) -or (Test-Path -LiteralPath (Join-Path $install 'VolcaDesk.exe')) -or
    -not (Test-Path -LiteralPath $fixture) -or -not (Test-Path -LiteralPath $config)) { throw 'Unexpected uninstall result' }
Write-Output 'OK uninstall preserved user files and settings'
