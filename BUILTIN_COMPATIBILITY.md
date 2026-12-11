# Stock builtin compatibility

Baseline is DLS 2.1.6, tag `upstream-dls-2.1.6` at `7aeb66ddff44f916ff7fafb043ab4476ef4409fe`. This matrix records the 30 stock catalogue entries and the Windows x64 scalar backend with companion ABI v7. [Stock names](Assets/Scripts/Description/Helpers/ChipTypeHelper.cs) · [Builtin catalogue](Assets/Scripts/Game/Project/BuiltinChipCreator.cs)

| Stock entries | Count | Reference and managed behavior | Scalar v7 execution |
| --- | ---: | --- | --- |
| NAND, 3-STATE BUFFER | 2 | NAND reads the low logic bit. The buffer copies the packed signal when enabled and emits the stock disconnected state otherwise. | Both opcodes native |
| CLOCK, PULSE, KEY | 3 | CLOCK follows frame and period. PULSE follows rising-edge and countdown state. KEY reads held A–Z or 0–9 from the host. | All three native. Keyboard input still comes from the host. |
| dev.RAM-8, ROM 256×16 | 2 | RAM updates on rising edges and reads the addressed word every step. ROM returns the high and low bytes of its addressed word. | Both native, with one frame per call |
| DOT DISPLAY, RGB DISPLAY | 2 | Each keeps a 256-word front buffer, a 256-word back buffer, and a previous-clock word. Rising edges reset or write the back buffer, then refresh the front buffer when requested. Outputs read current state every frame. | Both native, with one frame per call. Unity draws the front buffer. |
| LED, 7-SEGMENT | 2 | Presentation sinks. Unity reads the input pins and uses the LED color setting. | Native topology and no-op evaluation. Rendering is in Unity. |
| 4-1BIT, 8-1BIT, 8-4BIT, 4-8BIT, 1-8BIT, 1-4BIT | 6 | Split and merge preserve stock bit order and packed tristate flags. | All six native |
| BUS-1, BUS-4, BUS-8 | 3 | Bus origins copy the full packed signal from the hidden input to the output. | All three native |
| BUS-TERMINUS-1, BUS-TERMINUS-4, BUS-TERMINUS-8 | 3 | Hidden linked endpoints participate in the wire graph. The stock editor creates and manages the pairing. | Native topology and no-op evaluation |
| IN-1, IN-4, IN-8, OUT-1, OUT-4, OUT-8 | 6 | Editor and circuit-boundary pin entries. Root inputs come from the host and root outputs expose propagated pin state. | Native topology and arrivals |
| BUZZER | 1 | Reads raw pitch and volume, registers notes in traversal order, and smooths amplitudes after the frame. Unity turns amplitudes into samples. | Native evaluation emits ordered notes. The host replays them through stock-equivalent audio logic, one frame at a time. |

VCC and GND have no stock enum, catalogue entry, or default collection entry. A disconnected pin is the packed state `0xFFFF0000`. A driven low is `0x00000000`. Stock NAND can generate a driven high from disconnected inputs because their low logic bits are zero. Feeding that high to both inputs of another NAND generates a driven low. [Pin state](Assets/Scripts/Core/Simulation/PinState.cs) · [Stock simulator](Assets/Scripts/Simulation/Simulator.cs)

## Fault and timing behavior

- Memory addresses and Buzzer pitches use the raw low 16 bits of the pin state. RAM address 256 aliases the previous-clock word. RAM addresses above 256 fail after the clock update and any applicable reset. ROM checks the raw address against its actual stored word count. A short live ROM update raises `ArgumentException` and leaves the destination intact.
- DOT and RGB write at `256 + address`, so address 256 can overwrite the previous-clock word. A write above that alias faults before refresh. Reads use the entire 513-word array, including back-buffer aliases and the clock word at 512. Larger reads fault after the clock, reset, write, and refresh effects that have already occurred.
- Buzzer has 256 pitches, beginning at 27.5 Hz and advancing in thirds of a semitone. Volume 0 ignores the pitch. Nonzero volume is normalized against 15 and capped, then contributes to that pitch's gain-adjusted sum. An invalid pitch with nonzero volume marks the audio input active before raising `IndexOutOfRangeException`. Earlier notes remain registered and the frame does not run smoothing.
- A native address or pitch fault preserves stock partial state and consumes the faulting frame's seed. It does not count as a completed native frame or consume future frame seeds. Recovery continues from that state. [Native evaluator](native/dls_sim_native.c) · [Native host](Assets/Scripts/Core/Simulation/Backends/NativeScalarBackend.cs) · [Host audio](Assets/Scripts/Core/Simulation/SimAudio.cs)

## Verified development evidence

- The portable Windows x64 native DLL and standalone Release solution built cleanly. `Dls.Tests --require-native` matched stock on 14,008 synthetic snapshots across 34 circuits and two seeds, plus 650 MainTest snapshots across 50 circuits, per backend. The comparer includes packed pins and arrivals, memory, ordering, PCG state, and audio arrays and flags.
- PULSE, KEY, RAM and ROM each matched 206 directed snapshots with 205 native frames and zero fallback. BUZZER matched stock through 205 native trace frames plus recovery. A separate timed Buzzer check passed first-frame silence, audible amplitude, and fade after muting with three native frames. Each display matched through 201 native frames and four ordered faults, including startup and periodic reorders. The diagnostics check `NativeSteps` and `NativeBatches` because a scalar backend label also appears on managed fallback. [Diagnostic source](src/Dls.Tests/Program.cs) · [Snapshot comparer](src/Dls.Diagnostics/SnapshotComparison.cs)

## Unity and acceptance status

Stock starts each audio frame by clearing previous registrations, uses zero smoothing delta through the first simulation frame, and uses elapsed wall-clock time after that. The stock pause path clears registrations and advances the fade. The inspected VisualFix bridge uses `EnableAudio=false`, copies already-smoothed amplitudes, and calls stock pause while bypassing the stock step that binds its audio object. The headless timing check covers engine smoothing. Unity audio playback and pause, native v7 desktop behavior, and display rendering and editor interaction still need desktop verification.

These are engineering development diagnostics. Independent acceptance still needs externally supplied qualification and the applicable end-to-end desktop checks.
