# PhysX migration: client and transport audit

## Provenance and scope

Audit starts from media checkpoint73f5e24 (already fixes NativeProps.TickNow30→50). Adapter source is release b553852, not stale admin-build. Shipped adapter SHA256 e8c19bf1f484105cdca6abcc054107d056a7c0d531134a66be538a83aaf59de2 matches deployment report and saved release artifact. No production mutation.

## Confirmed defects / fixes

1. Client sends50 inputs/s but adapter token refill remains45/s. Burst180 masks it for~36s; thereafter valid control packets are dropped. Refill75/s retains burst180 and action limits, providing headroom for jump-triggered packets and jitter.
2. Motor profile2 was reused across30Hz legacy authority and50Hz PhysX. Adapter accepted every profile>=2; client accepted absent tick metadata as30Hz and up to240Hz although its PhysX predictor steps20ms. Introduce explicit profile3, require50Hz on both client and adapter, reject incompatible clients before world admission and incompatible worker before room readiness. Requires paired client+adapter rollout; not a standalone client update.

## Reviewed, not blindly changed

NativeMotionPrediction fixed20ms integration is intentional. Gravity30, mass2, damping and angular30 constants are physical values, not rates. NativeProps age/extrapolation, NativeGuest interpolation, screen/quest timeline consumers use negotiated TickHz; the known TickNow conversion was fixed by media. StageProps rope30FPS throttle is cosmetic. ACK low16 expansion uses bounded history and repeated ACK advances elapsed authority by tick delta/TickHz. Seated reconciliation clears prediction history; large corrections retain existing snap policy. Camera input uses aim/body transforms, not final shaken rendered camera. Legacy predictor branches remain for offline comparisons but cannot be selected by a joined profile3 room.

## Verification

Mod and adapter build pass. Isolated SDK A/B against exact shipped adapter and candidate, same released PhysX world:3000 stationary inputs/60s each. Shipped adapter logged denied counts1/51/101; candidate no denied input reports. Candidate advertises50/profile3 and rejects profiles1,2,4 before world admission. Shipped adapter admitted2 and4. Final ACK3000 both (latest ACK alone is not evidence of no loss). Logs /Users/server/.openclaw/workspace/tmp/physx220-audit/contract; candidate binary SHA57777076eb38e0997949de55caedef639a8f54893af4f1f3eaa256ba33938e46.

Real-game native-feel check passed with matching profile3 adapter/client: 1457 yaw checks, zero bob-steering mismatches; jump/landing, slide and three tumble/rise sequences observed. Saved camera/body traces and visually reviewed four-pose contact sheet. 1029 trace frames, 39.6 average FPS, p95 frame30.6ms; visible correction p95 0.0742m / max0.5965m (descriptive measurements, not a new threshold). No movement algorithm changed in this patch. Artifacts /Users/server/.openclaw/workspace/tmp/physx220-audit/native-{game,frames}.csv, game.log and feel.jpg. SDK test validates sustained rate independently of render FPS; neither test establishes 60/120/144FPS perceived smoothness.
