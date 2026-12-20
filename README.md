# VolcaDesk

A Windows sample librarian and pattern editor for the **KORG volca sample 2**. Listen to a whole beat on your PC, swap the kick without losing the rhythm, and see exactly what will change before you send anything back.

**[Download the Windows x64 installer](https://github.com/SimonArrowhead/VolcaDesk/releases/download/v0.2.60/VolcaDesk-0.2.60-beta-win-x64-Setup.exe)** · **[Download the portable ZIP](https://github.com/SimonArrowhead/VolcaDesk/releases/download/v0.2.60/VolcaDesk-0.2.60-beta-win-x64-Portable.zip)** · [Release notes and checksums](https://github.com/SimonArrowhead/VolcaDesk/releases/tag/v0.2.60) · [Instrukcja po polsku](docs/INSTRUKCJA-PL.md)

> **0.2.60 beta · Please back up your music first.** Both downloads are unsigned. Reading a library has been tested on a real volca sample 2. **Writing to the instrument is experimental and has only been tested on a simulator.** You can try the editor and export WAV files without sending anything.

![VolcaDesk showing the file browser, library, 16-step pattern grid, waveform and track editor](docs/volcadesk.png)

[See the Winamp-inspired skin](docs/winamp.png) · The screenshots use generated sounds and a simulated instrument. The folders are made up too.

## A few words before you download an EXE from a stranger

Hello,

I'm a proud mistake maker. I love my little volca sample 2. I really didn't enjoy the software that came with it. For a long time my solution was to complain about it and then use it anyway, because I can't code.

Then I got curious about what I could do with an LLM. I wanted to hear a sample, drag it onto a track and hear the beat. Somewhere along the way I also decided the whole thing should look a bit like Winamp. So here we are.

**I vibe coded the whole app with AI.** I described what I wanted, tried builds on my setup, sent screenshots and reported what went wrong. The coding agent wrote the C# code, tests, installer scripts and helped put this page together. One of the last things I found was that I could edit a pattern and the Send button would just sit there greyed out. There's a [test for that now](tests/UploadTests.cs).

I get why you might hesitate to run a random EXE, especially one made this way. You can [read the source](src), [build it yourself](#build-it-yourself) or ask an LLM to walk you through it. If you only wanted a way to check a suspicious kick drum, start with the waveform and keep your original files. I made this for myself, but maybe it will save someone else a bit of frustration too.

## What went wrong for me with KORG Librarian

[KORG's Windows Librarian](https://www.korg.com/us/support/download/software/0/867/4625/) manages samples and patterns. VolcaDesk is an independent app. These are observations from my own setup. I can't tell you that every Volca or every Windows MIDI driver behaves the same way.

| What I ran into | What VolcaDesk does | What I could verify |
| --- | --- | --- |
| The start of a sample looked different after a full library transfer. Reading slot 157 individually brought back the expected waveform. | Reads each occupied slot separately from its first audio frame. An optional second read can flag the first difference. | The difference in the original comparison was confined to the first 4,096 bytes, about 66 ms. In two early VolcaDesk downloads all 119 recordings matched my reference audio. This is a workaround on one device. It can't repair audio that was already damaged. |
| A second download could get stuck opening Windows MIDI ports. A stale percentage made it hard to tell whether anything was happening. | Keeps a working MIDI session open, checks the instrument again, and shows progress for the current attempt. The last complete library stays available if the next read fails. | Two consecutive hardware reads over the same session returned matching audio and all 16 patterns. Some USB failures still required reconnecting the cable. |
| I wanted to know whether the copy on my PC was still the same as the one on the Volca. | Checks a known local copy after download, shows differences and lets you keep both. It checks a replacement file and keeps a previous version. | File conflicts, cancelled saves and readback are covered by offline tests. A star means the item differs from the last confirmed device state, even after a local save. |

## What I added for making music

- **An editor you can hear.** Preview the ten tracks together. Left-click or paint hits across 16 steps. Right-click to skip a step for the whole pattern while keeping its hits. Adjust level, pan, speed, mute, loop, reverse, Motion and reverb settings.
- **Drag samples onto a beat.** Drop one onto a track to keep its rhythm, or onto the pattern name to find a free track. Move a group of slots in the library and their pattern assignments follow them. Ctrl+Z can put them back.
- **Waveform editing.** Zoom in, scrub in either direction, trim the start and end, adjust speed and level, and hold Shift for fine changes. Export a sample or one cycle of a pattern as WAV.
- **An audio file browser.** Select multiple files, drag them into the library and choose how to handle occupied slots. Drag samples back into a folder to export them. Compare the size after conversion with the available space before sending.
- **MIDI pattern import (beta).** Export a Standard MIDI File from FL Studio or another DAW. Pick a 16-step section and map up to ten parts to sounds. Try [the included beat](examples/VDESK-Beat.mid) with your own samples. Native DAW projects such as .flp need to be exported first.
- **A little desktop player.** Single play, a whole list, repeat, shuffle without repeats and shuffle repeat. Snap panels together, resize shared edges or roll a window up. Four skins and five interface languages (English, Polish, German, Spanish and Simplified Chinese). Some diagnostics are still in Polish.

## Try it

1. On Windows x64, run the installer or unzip the entire portable package and launch **VolcaDesk.exe**. Keep **VolcaPort.exe** beside it. Both packages include the .NET 10 runtime. MIDI drivers and FFmpeg are separate.
2. **Without hardware**, open Explorer with **F7** and drag a sound into the Library. A mono 16-bit PCM WAV at 31,250 Hz works directly. For conversion of other formats, put [FFmpeg and ffprobe](https://ffmpeg.org/download.html) on your PATH. Open Pattern Editor with **F8** and try the example under the MIDI import menu.
3. **With hardware**, connect one volca sample 2 by USB. Stop the sequencer. Press **Ctrl+D** to read the stored library, then **Ctrl+Shift+S** in the Library to save a separate .vlcspllib copy. Keep your original backups. The download covers the 200 sample slots and 16 stored patterns. Unsaved knob positions and computer-only project notes are outside that copy.
4. Click a sample to see its waveform. Select a pattern to open the editor. Try changing a hit and listen. The local mix approximates the hardware. Effects and Motion can sound different, and the preview tempo stays on the PC.

### Shortcuts that matter

| Keys | What happens |
| --- | --- |
| Ctrl+Z in Library | Undo the last import, move, rename or deletion. A batch counts as one action. |
| Ctrl+Z in Patterns / Pattern Editor | The list undoes the last pattern change across all rows. The editor undoes a change in the open pattern. |
| Ctrl+Z in Waveform | Undo an edit to the current sound. |
| Ctrl+S / Ctrl+Shift+S | Save the library / save a separate copy. In the Library and both pattern panels these always target the library. Elsewhere, when editing a disk file, they offer to overwrite that file or export a new Volca WAV. |
| F2 / F4 / F5 / F6 / F7 / F8 | Library / Patterns / Console / Waveform / Explorer / Pattern Editor. |

Undo changes the working copy in memory. It won't roll back a file or a write to the instrument. A new successful download clears the edit history.

### Before using USB or Send to Volca

- **USB recovery can briefly disconnect MIDI.** After a communication failure during download, the app may reopen MIDI, ask Windows to restart the Volca USB device or restart an external hub when it detects only the Volca there. If it detects other devices on the hub it asks first. Save your work in other apps and avoid a shared hub during a session. Esc cancels recovery, though Windows may finish an operation already in progress.
- **Send to Volca changes instrument memory.** Read the numbers and any positions marked for clearing. When both groups changed, send samples first, then click again to confirm patterns. It reads back each written item. Esc stops after the current item. Earlier writes remain on the device. Keep power and USB connected.
- There is no one-click full restore here. Cross-check important backups before relying on them. [Testing, limits and USB behaviour](docs/TESTING.md) explains what has and hasn't been tried.

## Build it yourself

Use a Windows x64 desktop with the .NET 10 SDK and the .NET Framework 4.x C# compiler. The small x86 WinMM helper is built alongside the main app. For the full offline tests, make sure ffmpeg.exe and ffprobe.exe are on PATH.

```powershell
git clone https://github.com/SimonArrowhead/VolcaDesk.git
Set-Location VolcaDesk
git checkout v0.2.60
dotnet build .\src -c Release
dotnet run --project .\tests -c Release
dotnet run --project .\src -c Release
```

The tests open desktop windows and use generated data with simulated MIDI. [Build the installer and portable ZIP](docs/BUILD.md) from the same source, or inspect [the MIDI helper](src/Transport/PortHost.cs), [USB recovery](src/MidiRecovery.cs) and [device write code](src/UploadProtocol.cs) first.

## What's in this repository

This is a clean source snapshot of the first public release. The app, MIDI helper, tests, example beat, icon and packaging scripts are here. The private development history, working notes, recordings, local libraries and logs stayed on my machine. The downloadable packages are under [Releases](https://github.com/SimonArrowhead/VolcaDesk/releases). GitHub's automatic source archives contain the code.

Found something weird? [Open an issue](https://github.com/SimonArrowhead/VolcaDesk/issues/new) with your version, what you clicked, what you expected and what happened. Please remove private paths and device identifiers from screenshots. You can also use **Report a bug** in the app. It opens a draft for you to review in your email client.

VolcaDesk is an independent project with no affiliation to KORG. The project code is available under the [MIT License](LICENSE). See [third-party components](docs/BUILD.md#third-party-components) for the libraries, runtime and build tools.
