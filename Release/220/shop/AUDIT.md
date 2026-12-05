# 2.20 festive shop

## Scope and preflight

Reuse the existing authoritative Rust purse and native menu/GLB loader; no economy SDK or new online service. Existing grounds are Meshy kit217/kit217b; retain them rather than replace working collision geometry. New display generated through Unity AI (Tripo 3.1), with walnut, brass, burgundy velvet and evergreen matching the current stall. Runtime pipeline is the existing game's Built-in pipeline, not URP. No render-pipeline package, shader package, config, schedule or production change.

## Audit and implementation

- Existing drinks remain six server-owned cups at 1 coin each; original distance, counter-space and held-stock checks preserved. The existing shared-stock rule (an unheld cup can be recalled to the counter by another purchase) is unchanged.
- Party popper: 1 coin, warm confetti; sparkler: 2 coins, 12 seconds; snow confetti: 1 coin, ice-blue paper. Keys 6/7/8 use the corresponding goods outside menus.
- Prices and item kinds validated exclusively by server. Purchases only within existing stall reach and not seated/tumbling. Whole price checked before deduction; 6-item bag, no negative balances.
- Use consumes once, with per-player effect-duration cooldown. 24 concurrent effects globally; saturated pool refuses before consuming. Positions originate from the server. Snapshot event ids dedupe playback; late join does not replay old pops.
- Unused inventory refunded on leaving before the existing purse persistence path saves it. Consumed goods stay paid; reconnect does not duplicate inventory or coins.
- Client uses a constant 24-slot ParticleSystem/AudioSource pool, maximum 90 particles per slot, no dynamic lights on fireworks. One non-shadowed warm display light. SFX use the game's SoundMasterGroup, mono 3D linear attenuation to 12 m, conservative volumes .24/.16. Voice, DJ and movie routing unchanged.
- Nine pictured cards fit the native popup, use native buttons and keyboard/gamepad grid navigation. Bag HUD uses the shipped item-prompt TMP font and the existing DJ HUD Cyrillic fallback chain, no input interception. Item activation is currently keyboard 6/7/8; no new gamepad binding.
- 400 ms buy-button debounce prevents rapid duplicate clicks; balances and counts are drawn from snapshots, not optimistic purchases.

## Generation provenance

Organization redos7, existing credit limits, no new payment/limit override. Total 49 Unity credits: display concept 4; background removal 1; Tripo model 39; popper 2; sparkler 3. Exact prompts/model IDs/settings/jobs in Authoring/shop220/*.unityai.json and generation logs. Cutout transparency checked (alpha 0–255; corner alpha 0). Mesh reviewed from all sides and UV view. Node transforms baked with Blender via normalize.py before existing static GLB loader.

Audio masters checked by Unity AI preview: popper 1.515 s, peak −1.7 dBFS, −27.3 LUFS; sparkler 4.049 s, −26.8 dBFS, −46.3 LUFS; no clips. Packaged popper trimmed 60 ms pre-roll; sparkler raised 20 dB locally to −6.8 dBFS/−26.3 LUFS. Final packaged preview: no clips/overs, loopJump 0. No claims of a human listening evaluation.

## Verification

- C# build: zero errors, three existing warnings.
- Adapter build: successful, profile3/presence dependencies included.
- Existing drink regression: 11 tests pass.
- Rust: 5 tests pass: atomic prices/insufficient funds, invalid kind, consume/cooldown, distance/refund, bag cap/reconnect accounting, global effect cap/expiry.
- First real-game run: 8 functional checks passed. Visual review led to a fix pass: replace initial legacy GUI bag text with TMP (final HUD-specific check required reusing the proven DJ fallback resolver; no single static face covered the requested mixed-case string); move display behind the lantern and stock its shelves; distinguish ice-blue product thumbnail.
- Second diagnostic run clicked a second purchase within the deliberate 400 ms debounce. Corrected the probe to wait 500 ms; no product workaround. Final run evidence is reported separately.

## Craft references

Read using-unity, craft-game-floors and its art-direction, VFX, game-audio, visual-scorecard references; unity-ai SKILL/models/show-result/errors. Checked Unity 6000.3 ParticleSystem.Emit and AudioSource.spatialBlend documentation (the game is 6000.3.28f1). Existing release skill governs real-player build and stand lock. No Editor-only URP checks claimed: verified in the actual Direct3D11 game player.

Scoped visual score after first fix pass: palette 4/5 (existing warm wood/brass vs cool snow), style 4/5, lighting depth 4/5, item silhouette 3/5 (small simple hand props), UI intentionality 3/5, feedback visibility 4/5. Character silhouette untouched/out of scope. Screenshot review is qualitative, not a benchmark.

## Integration

Gameplay includes the NativeCabaretClient patch from motion commit 14cbe49 for profile3. Adapter branch red/220-shop HEAD a9417ab merges presence3087595 and shop allowlist211f086. Parent can cherry-pick 211f086 onto its consolidated adapter (one allowlist hunk), preserving hall_lights/presence.

Probe: apply OutdoorViewChecks.patch to a scratch copy of the current shared probe, build ClientView.csproj with the usual GameManaged/BepInExCore variables, install only while holding /tmp/red-stand.lock. Run client_view_test.py --graphics --outdoor-check stall --arrive=18.4,0.6,-25 --source <shop-tree> --world-binary <shop-world> --luxon-binary <shop-adapter>. Probe is diagnostic-only, not shipped. No production deployment.
