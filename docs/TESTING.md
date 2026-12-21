# What has actually been tested?

## On a physical volca sample 2

I test sending changes from VolcaDesk to my own volca sample 2. The [automated transfer tests](../tests/UploadTests.cs) use a simulated device so they can interrupt a write or reject a sample without risking the music on my Volca.

During early development I compared the start of sample 157 after reading it on its own and after receiving a complete library in KORG Librarian. In the comparison that prompted this project, the audio difference was in the first 4,096 bytes. At 31,250 samples per second with two bytes per mono sample, that's 65.536 ms. The remainder matched. I don't know where in the original transfer or export path the difference was introduced.

VolcaDesk reads one slot at a time without trimming the attack. In two early downloads from one instrument, all 119 occupied slots (7,628,674 bytes of audio) matched the comparison library. Two consecutive reads on a shared MIDI session also returned identical sample data, names, levels, speeds and 16 patterns. More testing on other instruments would help.

To investigate a suspicious sample, keep the original library and listen to the start in Waveform. To compare two successive reads, set `debug.verifySampleReads` to `true` in [VolcaDesk.config.json](../src/VolcaDesk.config.json) beside the executable and download again. The default is off. Identical damage on both reads can still pass that check.

With 0.2.61, disconnecting the USB cable and plugging into a different port brought the connection status back. The next download completed without restarting the app. In another session with 0.2.62, a stalled read succeeded after a confirmed shared hub restart. I haven't isolated the cause of the stall. The earlier hub prompt in 0.2.63 and 0.2.64 was tested with simulated devices.

On a Windows 11 PC with the KORG USB-MIDI driver, the Volca was visible over USB but sent no identification bytes. I followed [KORG's guidance](https://www.korg.com/us/news/2026/0312/) and switched to the built-in Microsoft driver. On the same hub, the first read needed one more identification request. The next session got a reply on the first try. This is one setup and can't establish what caused every earlier stall.

After a transfer from 0.2.69, the 0.2.70 reader checked all 200 slots and read 16 stored patterns. It read each of the 13 occupied slots twice. Every pair of headers and audio buffers matched. The saved library also matched the download when reopened. This checks repeatability. It can't tell whether the sounds matched the original files before transfer.

## Tests for 0.2.75

- [Recent libraries](../tests/OpenLibraryTests.cs) covers startup, file associations, missing files, the five-entry limit and clearing the list without deleting files.
- [Slot filtering](../tests/SlotFilterTests.cs), [playback](../tests/PlayerTests.cs) and [Waveform](../tests/WaveTests.cs) cover original slot numbers, single-click preview, silent selection and the shared playback controls.
- [Built-in help](../tests/GuideTests.cs) checks the active window and localized guide. The Windows suite uses generated sounds and simulated MIDI for these tests.
- In the Web beta, three Edge restarts verified local project recovery, remembered edits and clearing sessions. Separate tests exercised 30 browser profiles, concurrent tabs, drag and drop, automatic SMP/PTN selection and a folder with 640 test files. Browser transfer tests for this update used simulated MIDI.

## Earlier offline tests for 0.2.70

- [Quick step editing](../tests/PatternSelectionTests.cs) checks all 160 grid squares at three sizes, toggling hits during playback, switching steps off without erasing hits, group edits, drag cancellation and undo. Empty patterns leave the Library selection and scroll position alone.
- [Opening a library](../tests/OpenLibraryTests.cs) checks the menu, Explorer, a second launch from Windows, paths with spaces and Unicode, pending changes and invalid files. [Update checks](../tests/UpdateTests.cs) exercise beta version ordering, offline release notes and the About dialog.
- [MIDI timeouts](../tests/ReplyTimeoutTests.cs) cover a silent first identification, late and partial replies, cancellation and missing write acknowledgements. [Send recovery](../tests/UploadRecoveryTests.cs) checks a slow USB restart, a busy port, changing devices and a fresh confirmation before writing.

- [Library and pattern undo](../tests/LibraryUndoTests.cs) covers group deletion, restoring a trimmed sound and its edit history, renaming, moving across slot 199, pattern edits between moves, shortcuts in all seven windows and clearing history on download.
- [Multi-selection](../tests/MultiSelectionTests.cs) covers batch placement, overwriting and skipping occupied slots, folder order, moving groups, independent undo, a simulated Recycle Bin, cancellation and WAV exports. A separate Windows test moved two of three generated WAVs to the actual Recycle Bin and restored both with Ctrl+Z. All three files matched their original bytes.
- [Pattern and track groups](../tests/PatternSelectionTests.cs) covers range selection, moving tracks with automation, editing hits and levels, clearing rows and restoring a group with one undo.
- [Automated send tests](../tests/UploadTests.cs) cover separate and combined transfers, memory limits, the themed confirmation dialog and slots marked for clearing. With **Send all**, a conflict in a pattern stopped the transfer before the first sample write. A sample readback mismatch prevented the pattern writes. When the simulated device rejected the last of three changes, retrying sent only that last pattern. Esc let the current sample finish and left the patterns pending.
- [USB recovery](../tests/RecoveryTests.cs) uses simulated devices and failures. It checks port changes, a stalled MIDI start, retrying without a reset, and confirmation before restarting a shared hub. The tests do not restart real USB hardware.
- Earlier builds also ran file round trips on copies of seven local reference libraries. Their source files and test copies had unchanged SHA-256 checksums after the run. The recordings are private and are unnecessary for the default tests.
- A separate installer test exercised all five languages, automatic selection, reinstallation and removal. It checked the driver warning with simulated KORG driver and tools entries and a Microsoft-only configuration. See [build instructions](BUILD.md).

## Things I would still be careful with

**Keep a separate backup.** Send changes the listed slots and patterns in device memory. If the Volca stops responding after a write, that item can still have a star even if the device saved it. Save your local edits separately before downloading again to check what the Volca contains.

**MIDI can still get stuck.** Windows can detect USB while its MIDI ports are unresponsive. If the MIDI helper fails to start in time, the app requests its termination and waits for Windows to release it before opening another session. Some failures still needed a cable reconnect. VolcaDesk keeps an open session after a successful download. Close the app to release the port before using another program. Press F5 for the console.

**Explorer Delete affects real files.** Use Ctrl+Z in the same folder during the same session while the files are still in the Windows Recycle Bin. If a new file occupies the original name, move or rename it before retrying. Unsaved edits in Waveform are outside the restored file.

**USB recovery can affect other apps.** If Windows stalls while opening MIDI, VolcaDesk may offer to restart a shared hub. You can choose **Try again** to leave USB alone. For other download failures the app can reopen MIDI, restart the Volca USB device or restart an external hub automatically if it detects only the Volca there. A shared hub needs confirmation. Windows can miss devices or ask for administrator approval. Other apps stay open but may need their MIDI input or output selected again.

**Playback is a preview.** The desktop mix and timing can differ from the hardware. Reverb, filtering, envelopes and Motion are not fully reproduced. Pattern WAV export is one cycle of the local mix.

**MIDI import is beta.** It uses Standard MIDI Files (type 0 or 1, PPQN timing), maps notes to parts and quantizes a chosen section to the step grid. It doesn't load a DAW session, plug-ins or the instruments that created the original sounds.
