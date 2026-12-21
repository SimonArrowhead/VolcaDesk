# Verify a download or compare a rebuild

Download `SHA256SUMS.txt` from the trusted release alongside the installer or portable ZIP. Before running or extracting anything, run the matching command in PowerShell in your download folder. Substitute your release version.

```powershell
Get-FileHash .\VolcaDesk-0.2.75-beta-win-x64-Setup.exe -Algorithm SHA256
Get-FileHash .\VolcaDesk-0.2.75-beta-win-x64-Portable.zip -Algorithm SHA256
```

Compare the entire hash with the line for that filename. Letter case does not matter. If the values differ, stop and check the version and download source. `MD5SUMS.txt` is available for compatibility with older tools. Prefer [SHA-256](https://learn.microsoft.com/powershell/module/microsoft.powershell.utility/get-filehash) for verification. A checksum alone cannot authenticate the publisher or audit the source.

## Rebuild both packages

Before tagging a release, update [RELEASES.md](../RELEASES.md) and paste both language sections into the GitHub release notes. The build embeds this file for offline use. The installer draws its panels locally using Windows fonts. A different font version can affect the installer checksum.

Keep the downloaded checksums outside the build folder. Start from the exact release sources in a clean directory. Run Windows PowerShell from the repository root.

```powershell
.\installer\Build.ps1 -Portable
Compare-Object (Get-Content "$HOME\Downloads\SHA256SUMS.txt") (Get-Content ".\build\0.2.75\SHA256SUMS.txt")
```

Adjust both paths as needed. If the command succeeds with no output, both lists match. With Git Bash, you can also copy the trusted manifests next to your locally built packages under different names and run `sha256sum --check published-SHA256SUMS.txt` or `md5sum --check published-MD5SUMS.txt`. Checking a local build against its own generated list only checks for changes since packaging.

The 0.2.75 release build used Windows x64, Windows PowerShell 5.1, .NET SDK 10.0.405, the .NET 10.0.16 runtime packs and Inno Setup 6.7.3 with Polish, German and Spanish messages. The script fetches and verifies the pinned Simplified Chinese messages. The SDK compiler targets x86 .NET Framework 4.x for the MIDI helper.

The build fixes ZIP order and dates, omits the Git suffix from the packaged version and uses [Inno Setup's `notimestamp` flag](https://jrsoftware.org/inno-setup/documentation/topic_filessection.htm) from 6.6.1 onward. Different SDKs, runtime packs, PowerShell versions, compiler versions or language files can change the bytes. Earlier packages predate these changes. Identical results were tested on one computer.
