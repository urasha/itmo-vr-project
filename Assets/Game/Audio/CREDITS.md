# Last Signal audio provenance

All 17 WAV files in `Clips/` were synthesized specifically for this project by
Codex (OpenAI) at the project owner's request, on 2026-09-29.
No external recordings, samples, music, voices or sound libraries were used.
There are no third-party authors, download links or attribution obligations.
Use, modify and redistribute these generated project assets with the game.
This statement describes provenance; it does not assert exclusive copyright in AI output.

Reproducible source: `Tools/Audio/generate_station_audio.py` at the repository root
(Python 3 and NumPy). Fixed random seed; 32 kHz, mono, 16-bit PCM WAV.

| Files | Synthesis / use |
|---|---|
| Hum_Fault, Hum_Stable | Harmonic machinery with filtered noise; continuous generator |
| Ventilation | Band-limited periodic noise; ceiling vent |
| Hull_Creak, Hull_Knock | Resonant frequency sweeps / damped metal modes; rare spatial events |
| Electrical_Crackle | Enveloped noise bursts; faulty cable only before repair |
| Module_Grab, Module_Release | Short muted mechanical contacts |
| Module_Impact_1..3 | Damped metal resonances; impact strength follows collision speed |
| Socket_Reject, Socket_Lock | Restrained rejection tone / mechanical latch |
| Power_Start | Four-second motor spin-up after repair |
| Deck_Step_1..3 | Muted deck impacts; continuous stick locomotion only |

## Editing and replacement

Open `Station Audio Settings.asset`: Atmosphere, Effects and Music are independent
0..1 gains and update during Play Mode. No AudioMixer asset is required.
The `Service Bay Audio` hierarchy contains the spatial emitters and optional empty
music source. Assign any properly licensed replacement AudioClips in the Inspector
and record their author, original URL and license here before distribution.
Music is intentionally absent. The optional source supports a quiet loop.

`Last Signal > Build Service Bay Audio` recreates the audio setup without duplicates;
it preserves the settings asset, but resets emitter positions and clip assignments.
Run it only when rebuilding this setup, not before every play/build.
The visual rebuilding command is independent of the audio hierarchy.

Random events occur every 14–28 seconds (24–42 after repair), one event at a time.
Loops fade in and crossfade over several seconds. No flashing or jump-scare cues.
Headset playback levels, spatial direction and audio CPU still require device testing.
