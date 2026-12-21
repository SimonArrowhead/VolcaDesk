# Building VolcaDesk 0.2.75

The [main project](../src/VolcaDesk.csproj) is a Windows Forms application written in C#. The .NET SDK compiler also builds VolcaPort.exe as a deterministic x86 executable against the Windows .NET Framework 4.x libraries. Keep both executables in the same directory.

## Build and test

Start PowerShell at the repository root on Windows x64. Install the .NET 10 SDK with Windows desktop support. The first restore needs access to NuGet. Put ffmpeg.exe and ffprobe.exe on PATH to run the audio tests.

```powershell
dotnet build .\src -c Release -warnaserror
dotnet run --project .\tests -c Release
```

The test app opens actual desktop windows. Leave the mouse and modifier keys alone until it closes. It uses a simulated MIDI transport and generated samples. You do not need a Volca. The optional command below also renders previews in a new directory. It only uses generated examples when no library file arguments are supplied.

```powershell
New-Item -ItemType Directory -Force .\build\previews
dotnet run --project .\tests -c Release -- .\build\previews\example.png
```

The two screenshots in the README use [ReadmePreview.cs](../tests/ReadmePreview.cs). Other test output may show machine-specific information. Check any image before sharing it.

## Package the release

Install Inno Setup 6.5 or later in the 6.x series with Polish, German and Spanish language files. The [build script](../installer/Build.ps1) downloads the Simplified Chinese language file from a pinned Inno Setup revision on the first run and verifies its SHA-256 checksum. You can pass `-Compiler` with the full path to ISCC.exe.

```powershell
.\installer\Build.ps1 -Portable
Get-Content .\build\0.2.75\SHA256SUMS.txt
```

The installer and ZIP use the same self-contained win-x64 publish directory. To exercise installer language selection, reinstallation and removal, run `.\installer\Test-Setup.ps1`. It builds a separate test installer in the build directory, with no registration or Start menu shortcuts. The production installer is for the current Windows user.

The script writes `SHA256SUMS.txt` and `MD5SUMS.txt` next to the finished packages. [Compare your build](../installer/README.md) with the published SHA-256 values from the [0.2.75 release](https://github.com/SimonArrowhead/VolcaDesk/releases/tag/v0.2.75). Building with a different SDK, runtime patch or packaging tool can produce different files. The packages are unsigned. The ZIP runs without installation but still stores user preferences on the PC.

## Third-party components

- The VolcaDesk code, MIDI helper, example beat and build scripts are released under the [MIT license](../LICENSE).
- [NAudio.WinMM](https://www.nuget.org/packages/NAudio.WinMM/2.2.1) and [NAudio.Wasapi](https://www.nuget.org/packages/NAudio.Wasapi/2.2.1) 2.2.1 handle audio output and Windows audio-session information. See the [NAudio notice](../src/NAudio-LICENSE.txt).
- The Windows packages include the .NET 10 runtime and Windows Desktop components with the license and third-party notices supplied by the runtime packages.
- [Inno Setup](https://jrsoftware.org/isinfo.php) builds the installer. [FFmpeg and ffprobe](https://ffmpeg.org/download.html) are separate tools used for audio conversion. Neither FFmpeg nor a KORG driver is distributed in these packages.
- All product names belong to their respective owners. VolcaDesk is an independent implementation. No KORG installer, firmware, factory library or sample pack is included.
