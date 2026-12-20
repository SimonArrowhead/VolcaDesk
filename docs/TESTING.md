# What has actually been tested?

## On a physical volca sample 2

During early development I compared the start of sample 157 after reading it on its own and after receiving a complete library in KORG Librarian. In the comparison that prompted this project, the audio difference was in the first 4,096 bytes. At 31,250 samples per second with two bytes per mono sample, that's 65.536 ms. The remainder matched. I don't know where in the original transfer or export path the difference was introduced.

VolcaDesk reads one slot at a time without trimming the attack. In two early downloads from one instrument, all 119 occupied slots (7,628,674 bytes of audio) matched the comparison library. Two consecutive reads on a shared MIDI session also returned identical sample data, names, levels, speeds and 16 patterns. More testing on other instruments would help.

To investigate a suspicious sample, keep the original library and listen to the start in Waveform. To compare two successive reads, set `debug.verifySampleReads` to `true` in [VolcaDesk.config.json](../src/VolcaDesk.config.json) beside the executable and download again. The default is off. Identical damage on both reads can still pass that check.

## Offline tests for 0.2.60

- [Library and pattern undo](../tests/LibraryUndoTests.cs) covers group deletion, restoring a trimmed sound and its edit history, renaming, moving across slot 199, pattern edits between moves, shortcuts in all seven windows and clearing history on download.
- [Multi-selection](../tests/MultiSelectionTests.cs) covers batch placement, overwriting and skipping occupied slots, wrapping, cancellation and WAV exports.
- [Writing to the instrument](../tests/UploadTests.cs) uses a simulated Volca. Tests check the outgoing commands, confirmation prompts, separate sample and pattern transfers, memory limits, interrupted transfers and readback mismatches.
- [USB recovery](../tests/RecoveryTests.cs) uses simulated devices and failures. The tests do not restart real USB hardware.
- The developer also ran file round trips on copies of seven local reference libraries. Their source files and test copies had unchanged SHA-256 checksums after the run. The recordings are private and are unnecessary for the default tests.
- A separate installer test exercised all five languages, automatic selection, reinstallation and removal. See [build instructions](BUILD.md).

## Things I would still be careful with

**Sending to the device is experimental.** There is no confirmed physical write test for this release. Keep an independent backup and avoid trying it first on a Volca holding your only copy of a project. No claim is made that every computer-only field survives a round trip through another librarian.

**MIDI can still get stuck.** Windows sometimes needed a cable reconnect or a power cycle. VolcaDesk keeps an open session after a successful download. Close the app to release the port before using another program. Press F5 for the console. If you see a Windows USB error, try a direct USB connection and check the cable before a session.

**USB recovery can affect other apps.** A failed download can trigger automatic recovery. VolcaDesk can request a restart of the MIDI connection, the Volca USB device or an external hub when the Volca appears to be its only device. A shared hub needs confirmation. A device list can be incomplete. Windows may show an elevation prompt. Other apps stay open but may need their MIDI input or output selected again.

**Playback is a preview.** The desktop mix and timing can differ from the hardware. Reverb, filtering, envelopes and Motion are not fully reproduced. Pattern WAV export is one cycle of the local mix.

**MIDI import is beta.** It uses Standard MIDI Files (type 0 or 1, PPQN timing), maps notes to parts and quantizes a chosen section to the step grid. It doesn't load a DAW session, plug-ins or the instruments that created the original sounds.
