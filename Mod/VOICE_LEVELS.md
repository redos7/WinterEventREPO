# Ordinary speech reference level

## Regression and correction

The 2.19 receiver began reliably routing native voice through the game's microphone mixer group. Previously the stock voice-template lookup normally found no prefab in cabaret, so native voices bypassed the mixer. The default master and voice buses each contribute −3 dB. PA already had an explicit reference-level adjustment; ordinary proximity speech did not. A simultaneous change from linear proximity falloff to the hall curve made conversation still quieter at several metres.

`NativeVoiceReference` restores the ordinary voice's dry nominal reference by +6 dB **before** the existing mixer. It does not change either user slider, microphone gain, capture, voice detection, encoded samples, or network transport. The mixer still applies master/voice volume, mute and room acoustics. Calibration glides over one DSP block on role changes. If there is no mixer route, no compensation is applied.

`StagePA` restores the prior linear 1.5–28 m distance law for ordinary, unamplified speech. The performer's quiet direct voice keeps the hall curve. Stage PA, DJ programme and screen audio are not boosted.

## Real-game validation

A controlled A/B changed only receiver routing and falloff within the same game instance, emulating the legacy and shipped 2.19 paths; this was not a run of an old binary. The sender was a genuine guest and used 30 kbit/s mono Opus at 48 kHz with the same locally synthesized Russian phrase in every take. Microphone hardware was not part of this test. Each measurement captured two full phrase periods at the game's AudioListener, with all unrelated sources muted and identical mixer settings.

| Receiver path, RMS dBFS | 1.5 m | 4 m | 8 m |
|---|---:|---:|---:|
| 2.19 mixer + hall falloff | −28.26 | −31.32 | −34.31 |
| Legacy bypass + linear falloff | −24.19 | −25.04 | −26.62 |
| Corrected receiver | −22.31 | −23.16 | −24.74 |
| Corrected, voice slider muted | ≤−120 | ≤−120 | ≤−120 |

The regression lost 4.07/6.28/7.69 dB. Corrected speech is within 1.9 dB of the old dry path; the remaining increase is the hall's reverberant energy. Highest output sample was 0.472 at the tested default settings, with no clipping. All ten speech-level, mute and clipping assertions passed. An independent twelve-take sweep isolated the routing and distance-law losses separately.

The test-only `HallViewChecks` A/B override must run immediately after `StagePA.Frame`, not only in LateUpdate: otherwise the audio thread can briefly observe the production gain between the two callbacks and invalidate the emulated old path. No test overrides live in the mod.
