# Last Signal audio provenance

## Original procedural station effects

The original 17 station-effect WAV files in `Clips/` were synthesized specifically for this project by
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

## Russian rescue response / LS-02 / 2026-11-03

`Clips/Rescue_Response_RU.wav` is synthetic speech generated for this project with
the HeyGen narrator workflow. Public catalog voice **Nadia**, voice ID
`aa28b796ef284c5a80497034afe9d93e`; requested/returned engine **Orca**; language `ru`,
speed 1.0. No custom voice clone or real-person impersonation was requested.
Generation request: `7ee1af091b674af99c1fa2f5518484df`.

Exact submitted text:

> Станция, это спасательный центр. Ваш сигнал принят. Координаты подтверждены. Спасательная группа уже в пути. Оставайтесь у пульта связи. Мы вас слышим.

Source audio: https://resource2.heygen.ai/text_to_speech/6a1b561b771c481aa03c741550764350/aa28b796ef284c5a80497034afe9d93e/id=76982e33-57bb-42cf-a2b8-d1a8ac9b772d.wav

The returned URL has a `.wav` suffix but contains MP3 audio, mono 44.1 kHz.
The original is retained locally in `Artifacts/RescueResponse/Original_Response_RU.mp3`
(SHA256 `A73838434B59AB880F1587ED10C419498D8DB9CA3D74990993FCD3DD57BBE6DC`).
FFmpeg decoded it to mono 24 kHz PCM16 WAV without changing wording, speed, pitch,
or trimming. Measured delivered duration: **11.154292 s**. Provider metadata and
word timestamps are retained in `Artifacts/RescueResponse/speech-generation.json`.
These local artifacts are ignored by Git; the delivered WAV and this provenance are tracked.

Generated through HeyGen under the service/account's applicable terms; this clip
is not one of the procedural station effects. Russian subtitles preserve the
full reply. Delivery/pronunciation and the final headset mix still need listening
review; format/duration and provider timestamps do not constitute that review.
