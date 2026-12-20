# Build with Windows PowerShell or pwsh. Only the current build goes into the package.
[CmdletBinding()]
param([string]$Compiler, [switch]$SmokeTest, [switch]$Portable)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$project = Join-Path $root 'src\VolcaDesk.csproj'
$version = ([xml](Get-Content -LiteralPath $project -Raw -Encoding UTF8)).Project.PropertyGroup.Version
if ($version -notmatch '^\d+\.\d+\.\d+$') { throw 'Invalid version' }
if (-not $Compiler) {
    $Compiler = @("$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe",
        (Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'Inno Setup 6\ISCC.exe'),
        (Get-Command ISCC.exe -ErrorAction SilentlyContinue).Source) |
        Where-Object { $_ -and (Test-Path -LiteralPath $_ -PathType Leaf) } | Select-Object -First 1
}
if (-not $Compiler) { throw 'Install Inno Setup 6.5 or later, or pass -Compiler.' }
$build = Join-Path $root 'build'
$tools = New-Item -ItemType Directory -Force -Path (Join-Path $build 'installer-tools')
# Chinese Simplified messages by Zhenghan Yang, from the official Inno Setup repository.
$messages = Join-Path $tools.FullName 'ChineseSimplified.isl'
$source = 'https://raw.githubusercontent.com/jrsoftware/issrc/6ef32198ef1f7b7b375cd4b6b90896c2a58eb4c2/Files/Languages/ChineseSimplified.isl'
$expected = 'E0B0B350E2245F3C5E65586DFE43D574F6E7F06F2261149ABA284954B3FC9A8D'
if (-not (Test-Path -LiteralPath $messages)) {
    Invoke-WebRequest -UseBasicParsing -Uri $source -OutFile $messages -TimeoutSec 30
}
if ((Get-FileHash -LiteralPath $messages -Algorithm SHA256).Hash -ne $expected) {
    throw 'Unexpected ChineseSimplified.isl. Check the cached file before rebuilding.'
}

$work = New-Item -ItemType Directory -Path (Join-Path $build ('setup-' + [guid]::NewGuid().ToString('N')))
$payload = Join-Path $work.FullName 'payload'
$output = Join-Path $build $version
if ($SmokeTest) { $output = $work.FullName }
New-Item -ItemType Directory -Path $output -Force | Out-Null
# A checkout and the same sources extracted from a ZIP should produce identical binaries.
& dotnet publish $project -c Release -r win-x64 --self-contained true -p:DebugType=None -p:IncludeSourceRevisionInInformationalVersion=false --nologo -warnaserror -o $payload
if ($LASTEXITCODE -ne 0) { throw 'dotnet publish failed' }
$runtime = Get-Content -Raw -LiteralPath (Join-Path $payload 'VolcaDesk.runtimeconfig.json') | ConvertFrom-Json
$packages = (Get-Content -Raw -LiteralPath (Join-Path $root 'src\obj\project.assets.json') | ConvertFrom-Json).packageFolders.PSObject.Properties.Name
foreach ($fw in $runtime.runtimeOptions.includedFrameworks) {
    $package = $fw.name.ToLowerInvariant() + '.runtime.win-x64\' + $fw.version
    $folder = $packages | ForEach-Object { Join-Path $_ $package } | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
    if (-not $folder) { throw "Missing runtime package $package" }
    foreach ($notice in 'LICENSE','LICENSE.TXT','THIRD-PARTY-NOTICES.TXT') {
        $path = Join-Path $folder $notice
        if (Test-Path -LiteralPath $path) {
            Copy-Item -LiteralPath $path -Destination (Join-Path $payload ($fw.name + '-' + $notice))
        }
    }
}
foreach ($file in 'VolcaDesk.exe','VolcaPort.exe','VDESK-Beat.mid','VolcaDesk-LICENSE.txt','NAudio-LICENSE.txt','coreclr.dll','System.Windows.Forms.dll') {
    if (-not (Test-Path -LiteralPath (Join-Path $payload $file))) { throw "Missing $file" }
}
$unexpected = Get-ChildItem -LiteralPath $payload -Recurse -File | Where-Object {
    $_.Extension -notin '.dll','.exe','.json','.txt','.mid' -and $_.Name -notlike '*-LICENSE' -or
    ($_.Extension -eq '.json' -and $_.Name -notin 'VolcaDesk.deps.json','VolcaDesk.runtimeconfig.json','VolcaDesk.config.json') -or
    ($_.Extension -eq '.mid' -and $_.Name -ne 'VDESK-Beat.mid')
}
if ($unexpected) { throw ('Unexpected payload files: ' + ($unexpected.Name -join ', ')) }
& (Join-Path $PSScriptRoot 'WizardArt.ps1') -Folder $work.FullName -Version $version
$options = @('/Q',"/O$output","/DAppVersion=$version","/DPayload=$payload","/DChineseMessages=$messages","/DArt=$($work.FullName)")
if ($SmokeTest) { $options += "/DSmokeTest=$($work.Name)" }
& $Compiler @options (Join-Path $PSScriptRoot 'VolcaDesk.iss')
if ($LASTEXITCODE -ne 0) { throw 'ISCC failed' }
$result = Get-Item -LiteralPath (Join-Path $output "VolcaDesk-$version-beta-win-x64-Setup.exe")
if ($Portable) {
    Add-Type -AssemblyName System.IO.Compression
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $archive = Join-Path $work.FullName "VolcaDesk-$version-beta-win-x64-Portable.zip"
    # ZIP records local times and enumeration order. Make both independent of the build machine.
    $files = [IO.Directory]::GetFiles($payload, '*', [IO.SearchOption]::AllDirectories)
    [Array]::Sort($files, [StringComparer]::Ordinal)
    $stamp = [DateTimeOffset]::new(1980, 1, 1, 0, 0, 0, [TimeSpan]::Zero)
    $zip = [IO.Compression.ZipFile]::Open($archive, [IO.Compression.ZipArchiveMode]::Create)
    try {
        foreach ($file in $files) {
            $name = $file.Substring($payload.Length + 1).Replace('\', '/')
            $entry = $zip.CreateEntry($name)
            $entry.LastWriteTime = $stamp
            $stream = $entry.Open()
            try {
                $sourceFile = [IO.File]::OpenRead($file)
                try { $sourceFile.CopyTo($stream) } finally { $sourceFile.Dispose() }
            } finally { $stream.Dispose() }
        }
    } finally { $zip.Dispose() }
    if (-not $SmokeTest) {
        Copy-Item -LiteralPath $archive -Destination $output
        Remove-Item -LiteralPath $archive
    }
}
& (Join-Path $PSScriptRoot 'Write-Checksums.ps1') -Directory $output -Version $version -Portable:$Portable
# Only remove the fresh publish directory after compilation succeeds.
$path = (Resolve-Path -LiteralPath $payload).Path
if ($work.Parent.FullName -ne $build -or $work.Name -notmatch '^setup-[0-9a-f]{32}$' -or
    $path -ne (Join-Path $work.FullName 'payload') -or ((Get-Item -LiteralPath $path).Attributes -band [IO.FileAttributes]::ReparsePoint)) {
    throw 'Unexpected staging path'
}
Remove-Item -LiteralPath $path -Recurse -Force
if (-not $SmokeTest -and -not (Get-ChildItem -LiteralPath $work.FullName -Force)) {
    Remove-Item -LiteralPath $work.FullName
}
$result
