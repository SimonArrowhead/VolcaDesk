# VolcaDesk

A Windows sample librarian and pattern editor for the **KORG volca sample 2**. Listen to a whole beat on your PC, swap the kick without losing the rhythm, and see exactly what will change before you send anything back.

**[Launch Web beta](https://simonarrowhead.github.io/VolcaDesk/?lang=en)** · **[Download the Windows x64 installer](https://github.com/SimonArrowhead/VolcaDesk/releases/download/v0.2.75/VolcaDesk-0.2.75-beta-win-x64-Setup.exe)** · **[Download the portable ZIP](https://github.com/SimonArrowhead/VolcaDesk/releases/download/v0.2.75/VolcaDesk-0.2.75-beta-win-x64-Portable.zip)** · [Release notes and checksums](https://github.com/SimonArrowhead/VolcaDesk/releases/tag/v0.2.75) · [Instrukcja po polsku](docs/INSTRUKCJA-PL.md)

> **0.2.75 beta** · Save a separate copy of your library before sending changes to the Volca.

![VolcaDesk showing the file browser, library, 16-step pattern grid, waveform and track editor](docs/volcadesk.png)

Both screenshots use generated sounds and a simulated instrument. The folders are made up too.

## What's changed since 0.2.70?

**Pick up where you left off.** VolcaDesk reopens your last saved library on startup. Double-clicking another file opens that one instead. The player menu’s **Open recent** lists up to five files. Clearing the list leaves your files on disk.

**Audition samples with one click.** Click a recording in Library to hear it. Selecting a group, dragging samples or choosing a pattern stays silent. Try **Previous**, **Play/Pause** and **Next** in Waveform to compare sounds.

**Find recordings faster.** Turn off **Show empty slots** to keep just the recorded sounds with their original slot numbers. The setting persists. **Read from Volca** now sits beside **Send to Volca**.

**Get help in the active window.** Press **F1** for instructions in five languages. The release also fixes overlapping labels in Settings and pattern import, keeps keyboard focus on lists when a waveform loads, and improves snapping across monitors with different scaling.

### [VolcaDesk Web beta](https://simonarrowhead.github.io/VolcaDesk/?lang=en)

Try the demo or open a local library in your browser. Click Library for **SMP** or a pattern panel for **PTN**. With **Remember session** on, the same browser profile can restore your edits and up to five recent projects. Save a separate file with **Ctrl+S** before clearing site data. Audio and library files stay on your machine.

For USB transfers use Chrome or Edge and allow Web MIDI with SysEx. The Windows app provides automatic reconnection and driver guidance. In the browser, reconnect manually if the device disconnects.

You can roll up the player at any time. Close it last, after closing the other windows, including rolled-up panels. Use **View** or **F10** to bring windows back.

Move the windows aside to see the [counter](counter/). The large digits show the same number of unique public IP addresses for everyone. The smaller dotted numbers show your visitor number and **All visits**, including repeat visits and page reloads. A shared connection can give several people the same number. A new address can give you a different one. Visitor numbers stop at 9999. All visits keeps counting. It starts with one visit for each address already recorded, as earlier repeat visits were never tracked.

With the counter enabled, the hosted Web app registers a page load with the [counter service](https://volcadesk-visitors.hillybrine128.chatgpt.site/) and checks both totals every 30 seconds while the tab is visible. These checks do not add visits. The database holds a keyed digest and a number per address, plus one aggregate visit count. Requests send no files, cookies or referrer. Uncheck **View → Visitor counter** to hide it and stop requests in that browser. Local builds skip the counter.

### Earlier changes in [0.2.70](https://github.com/SimonArrowhead/VolcaDesk/releases/tag/v0.2.70)

**Edit the beat right on the track list.** In **Patterns and tracks** (F4), left-click a square to add or remove a hit. Right-click to skip that step across the whole pattern. Right-click again and the hits come back. Drag along a row to change several steps, even during playback. One **Ctrl+Z** undoes the whole drag.

| What used to happen | What 0.2.70 does |
| --- | --- |
| Picking an empty pattern could jump the Library back to slot 000. | Empty patterns and unused tracks leave the selection and scroll position alone. A track that really uses a sound in slot 000 still takes you there. |
| USB looked connected, but the first send from a file could stall at 0%. | If the Volca sends no identification bytes, the app asks for the model once more on the same ports. A partial reply stops the attempt. A timeout shows the failed request and byte count. Writes are never repeated automatically. |
| After a slow USB restart, Send could stay grey even with edits pending. | The Library shows when Windows is still releasing MIDI. **Retry send** waits up to 30 seconds. You can stop waiting, keep the open file and review the changes again before sending. |

**Open your saved library.** Use **Ctrl+O** in the player, choose a **LIB** file in Explorer or double-click a `.vlcspllib` in Windows after choosing VolcaDesk as the default. The running app asks before replacing your work. Dialogs follow the current skin and separate Cancel from actions that change data.

**Check for updates.** VolcaDesk checks public GitHub releases at startup. **About → Check for updates** shows the changes on demand. You choose whether to download and install anything. The check sends no library data, local paths or logs.

**Windows 11 MIDI.** On 24H2 and later, setup can detect the KORG driver for the Volca or the KORG USB-MIDI tools. It shows the detected version, [KORG's instructions](https://www.korg.com/us/news/2026/0312/) and a Windows Update button. Setup leaves drivers unchanged. [What worked on my hub](docs/TESTING.md#on-a-physical-volca-sample-2) · [Full change list in English and Polish](RELEASES.md)

### Sending samples and patterns together in [0.2.65](https://github.com/SimonArrowhead/VolcaDesk/releases/tag/v0.2.65)

Changed a kick and the beat that uses it? When you edit both samples and patterns, **Library → Send to Volca → Send all** lets you confirm both lists at once. Check the numbers first, including any slots or patterns marked for clearing. Only the listed changes go to the Volca.

VolcaDesk checks both lists before writing anything, then writes and reads back the samples before moving on to patterns. You can still choose **Send samples** or **Send patterns** separately. [What happens if I press Esc?](#before-using-usb-or-send-to-volca)

### Also in [0.2.64](https://github.com/SimonArrowhead/VolcaDesk/releases/tag/v0.2.64)

Since the first public beta, you can select several files, samples, patterns or tracks and move them together. Try selecting an open and a closed hi-hat and turning both down in one go. Their relative levels stay intact until one hits its limit. One **Ctrl+Z** puts both back.

The player now tells you when the USB connection drops and watches for the Volca to return, even in a different port. If Windows stalls while opening MIDI, you can get an earlier prompt about a shared USB hub. [Recovery still has limits](docs/TESTING.md#things-i-would-still-be-careful-with).

## A few words before you download an EXE from a stranger

Hello,

I'm a proud mistake maker. I love my little volca sample 2. I really didn't enjoy the software that came with it. For a long time my solution was to complain about it and then use it anyway, because I can't code.

Then I got curious about what I could do with an LLM. I wanted to hear a sample, drag it onto a track and hear the beat. Somewhere along the way I also decided the whole thing should look a bit like Winamp. So here we are.

**I vibe coded the whole app with AI.** I describe what I want, try builds on my setup and test sending changes to my own volca sample 2. When something goes wrong, I send screenshots and explain what happened. The coding agent wrote the C# code, automated tests and installer scripts and helped put this page together. For example, I could edit a pattern and the Send button would just sit there greyed out. There's a [test for that now](tests/UploadTests.cs).

I get why you might hesitate to run a random EXE, especially one made this way. You can [read the source](src), [build it yourself](#build-it-yourself) or ask an LLM to walk you through it. If you only wanted a way to check a suspicious kick drum, start with the waveform and keep your original files. I made this for myself, but maybe it will save someone else a bit of frustration too.

## What went wrong for me with KORG Librarian

[KORG's Windows Librarian](https://www.korg.com/us/support/download/software/0/867/4625/) manages samples and patterns. VolcaDesk is an independent app. These are observations from my own setup. I can't tell you that every Volca or every Windows MIDI driver behaves the same way.

| What I ran into | What VolcaDesk does | What I could verify |
| --- | --- | --- |
| The start of a sample looked different after a full library transfer. Reading slot 157 individually brought back the expected waveform. | Reads each occupied slot separately from its first audio frame. An optional second read can flag the first difference. | The difference in the original comparison was confined to the first 4,096 bytes, about 66 ms. In two early VolcaDesk downloads all 119 recordings matched my reference audio. This is a workaround on one device. It can't repair audio that was already damaged. |
| A second download could get stuck opening Windows MIDI ports. A stale percentage made it hard to tell whether anything was happening. | Keeps a working MIDI session open, checks the instrument again, and shows progress for the current attempt. The last complete library stays available if the next read fails. | Two consecutive hardware reads over the same session returned matching audio and all 16 patterns. Some USB failures still required reconnecting the cable. |
| I wanted to know whether the copy on my PC was still the same as the one on the Volca. | Checks a known local copy after download, shows differences and lets you keep both. It checks a replacement file and keeps a previous version. | Offline tests cover file conflicts, cancelled saves and readback. A star marks a change or an item the app hasn't verified on the Volca. Saving to disk is a separate step. |

## What I added for making music

- **An editor you can hear.** Preview the ten tracks together. Left-click or paint hits across 16 steps. Right-click to skip a step for the whole pattern while keeping its hits. Adjust level, pan, speed, mute, loop, reverse, Motion and reverb settings.
- **Drag samples onto a beat.** Drop one onto a track to keep its rhythm, or onto the pattern name to find a free track. Move a group of slots in the library and their pattern assignments follow them. Ctrl+Z can put them back.
- **Waveform editing.** Zoom in, scrub in either direction, trim the start and end, adjust speed and level, and hold Shift for fine changes. Export a sample or one cycle of a pattern as WAV.
- **An audio file browser.** Select multiple files, drag them into the library and choose how to handle occupied slots. Drag samples back into a folder to export them. Compare the size after conversion with the available space before sending.
- **MIDI pattern import (beta).** Export a Standard MIDI File from FL Studio or another DAW. Pick a 16-step section and map up to ten parts to sounds. Try [the included beat](examples/VDESK-Beat.mid) with your own samples. Native DAW projects such as .flp need to be exported first.
- **A little desktop player.** Single play, a whole list, repeat, shuffle without repeats and shuffle repeat. Snap panels together, resize shared edges or roll a window up. Four skins and five interface languages (English, Polish, German, Spanish and Simplified Chinese). Some diagnostics are still in Polish.

![VolcaDesk in the Winamp skin with the closed and open hi-hats selected in the Library, track grid and Pattern Editor](docs/winamp.png)

*Choose **▼ → Theme → Winamp** for this look. Here I selected tracks 04 and 05 together. The waveform shows one cycle of the beat.*

## Try it

1. On Windows x64, run the installer or unzip the entire portable package and launch **VolcaDesk.exe**. Keep **VolcaPort.exe** beside it. Both downloads are unsigned and include the .NET 10 runtime. MIDI drivers and FFmpeg are separate.
2. **Without hardware**, open Explorer with **F7** and drag a sound into the Library. A mono 16-bit PCM WAV at 31,250 Hz works directly. For conversion of other formats, put [FFmpeg and ffprobe](https://ffmpeg.org/download.html) on your PATH. Open Pattern Editor with **F8** and try the example under the MIDI import menu.
3. **With hardware**, connect one volca sample 2 by USB. Stop the sequencer. Press **Ctrl+D** to read the stored library, then **Ctrl+Shift+S** in the Library to save a separate .vlcspllib copy. Keep your original backups. The download covers the 200 sample slots and 16 stored patterns. Unsaved knob positions and computer-only project notes are outside that copy.
4. Click a sample to hear it and see its waveform. Click a square in the track grid to change a hit. For more controls, click the pattern name or the track's sample name to open the editor. The local mix approximates the hardware. Effects and Motion can sound different, and the preview tempo stays on the PC.

### Shortcuts that matter

| Keys | What happens |
| --- | --- |
| F1 | Help for the active window. |
| Ctrl+Shift+↑ / ↓ / Home / End | Extend the selection in Library or Explorer while keeping earlier rows. |
| Ctrl+O | Open a saved library from the player. In Explorer this picks a folder. |
| Ctrl+click / Shift+click / Ctrl+A | Toggle a row, select a range or select all. Works in Explorer, Library, Patterns and Tracks, and on the track numbers in Pattern Editor. Ctrl+Shift+click adds another range. |
| Ctrl+↑ / Ctrl+↓ | Move the selection one row, keeping gaps. Explorer remembers the order for playback and import in each folder until you quit. This leaves filenames alone. |
| Delete | Check the confirmation first. Library clears sample slots, Patterns clears the selected patterns or tracks, and Explorer moves actual files to the Windows Recycle Bin. |
| Ctrl+Z in Explorer | Undo a move or restore a deleted group in the current folder. The files must still be in the Recycle Bin. A name conflict stops the restore so you can resolve it and try again. |
| Ctrl+Z in Library | Undo the last import, move, rename or deletion. A batch counts as one action. |
| Ctrl+Z in Patterns / Pattern Editor | The list undoes the last pattern change across all rows. The editor undoes a change in the open pattern. |
| Ctrl+Z in Waveform | Undo an edit to the current sound. |
| Ctrl+S / Ctrl+Shift+S | Save the library / save a separate copy. In the Library and both pattern panels these always target the library. Elsewhere, when editing a disk file, they offer to overwrite that file or export a new Volca WAV. |
| F2 / F4 / F5 / F6 / F7 / F8 | Library / Patterns / Console / Waveform / Explorer / Pattern Editor. |

Library and pattern undo affect your working copy in memory. Saved libraries and writes to the instrument stay as they are. A new successful download clears the library's edit history. Explorer has its own history of up to 64 actions per session.

### Before using USB or Send to Volca

- **Check the slot numbers when sending a file from disk.** If you haven't read the Volca in this session, a star can simply mean the app hasn't checked that item yet. Sending a sample can replace a different sound in the same slot. To compare first, save your file, read the Volca with Ctrl+D, then reopen the file with Ctrl+O.
- **USB recovery can interrupt MIDI.** An opening timeout alone never triggers an automatic USB reset. If the Volca shares a hub, the app may offer to restart it. Other download errors can trigger automatic recovery of the Volca or a hub where it is the only detected device. [See how recovery works](docs/TESTING.md#things-i-would-still-be-careful-with).
- **Send to Volca changes instrument memory.** Look through both lists before choosing **Send all**. Keep power and USB connected. **Esc** stops the transfer after the current item. If the transfer stops or a write fails, earlier writes stay on the device. Check the confirmed count and any items still marked with a star. On retry, VolcaDesk skips changes it has already verified.
- There is no one-click full restore here. Cross-check important backups before relying on them. [Testing, limits and USB behaviour](docs/TESTING.md) explains what has and hasn't been tried.

## Build it yourself

Use a Windows x64 desktop with the .NET 10 SDK and .NET Framework 4.x. The SDK compiler builds the small x86 WinMM helper alongside the main app. For the full offline tests, make sure ffmpeg.exe and ffprobe.exe are on PATH.

```powershell
git clone https://github.com/SimonArrowhead/VolcaDesk.git
Set-Location VolcaDesk
git checkout v0.2.75
dotnet build .\src -c Release
dotnet run --project .\tests -c Release
dotnet run --project .\src -c Release
```

The tests open desktop windows and use generated data with simulated MIDI. [Build the installer and portable ZIP](docs/BUILD.md) from the same source, or inspect [the MIDI helper](src/Transport/PortHost.cs), [USB recovery](src/MidiRecovery.cs) and [device write code](src/UploadProtocol.cs) first.

To compare a download or a rebuild, use the [SHA-256 list](https://github.com/SimonArrowhead/VolcaDesk/releases/download/v0.2.75/SHA256SUMS.txt) for this release. There's also an [MD5 list](https://github.com/SimonArrowhead/VolcaDesk/releases/download/v0.2.75/MD5SUMS.txt) for older tools. [Verification instructions](installer/README.md) include the tool versions I used.

## What's in this repository

This repository contains the app, MIDI helper, tests, example beat, icon and packaging scripts for the public releases. The private development history, working notes, recordings, local libraries and logs stayed on my machine. The downloadable packages are under [Releases](https://github.com/SimonArrowhead/VolcaDesk/releases). GitHub's automatic source archives contain the code.

Found something weird? [Open an issue](https://github.com/SimonArrowhead/VolcaDesk/issues/new) with your version, what you clicked, what you expected and what happened. Please remove private paths and device identifiers from screenshots. You can also use **Report a bug** in the app. It opens a draft for you to review in your email client.

VolcaDesk is an independent project with no affiliation to KORG. The project code is available under the [MIT License](LICENSE). See [third-party components](docs/BUILD.md#third-party-components) for the libraries, runtime and build tools.
